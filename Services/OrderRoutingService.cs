using System.Globalization;
using synapse_order_router.Models;
using synapse_order_router.Services.Interfaces;

namespace synapse_order_router.Services;

public sealed class OrderRoutingService : IOrderRoutingService
{
    private const double SimilarRatingThreshold = 1.0;

    private readonly ISupplierDataService _supplierDataService;
    private readonly IProductDataService _productDataService;

    public OrderRoutingService(ISupplierDataService supplierDataService, IProductDataService productDataService)
    {
        _supplierDataService = supplierDataService;
        _productDataService = productDataService;
    }

    public RouteResult Route(RouteOrderRequest request)
    {
        var validationErrors = ValidateRequest(request);
        if (validationErrors.Count > 0)
        {
            return new RouteResult
            {
                Feasible = false,
                Errors = validationErrors
            };
        }

        var products = _productDataService.GetAll();
        var productLookup = products
            .GroupBy(product => product.ProductCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        var itemContexts = BuildItemContexts(request, productLookup);
        if (itemContexts.Errors.Count > 0)
        {
            return new RouteResult
            {
                Feasible = false,
                Errors = itemContexts.Errors
            };
        }

        if (itemContexts.Items.Count > 63)
        {
            return new RouteResult
            {
                Feasible = false,
                Errors = ["Orders with more than 63 line items are not supported by the current routing engine."]
            };
        }

        var suppliers = _supplierDataService.GetAll()
            .Select(supplier => BuildSupplierContext(supplier, itemContexts.Items, request.CustomerZip, request.MailOrder))
            .Where(context => context.CoveredItemMask != 0UL)
            .ToList();

        var uncoveredErrors = FindUncoveredItemErrors(itemContexts.Items, suppliers);
        if (uncoveredErrors.Count > 0)
        {
            return new RouteResult
            {
                Feasible = false,
                Errors = uncoveredErrors
            };
        }

        var routing = BuildRoutingDecision(itemContexts.Items, suppliers);
        if (routing.Count == 0)
        {
            return new RouteResult
            {
                Feasible = false,
                Errors = ["No feasible routing decision could be produced for this order."]
            };
        }

        return new RouteResult
        {
            Feasible = true,
            Routing = routing
        };
    }

    private static List<string> ValidateRequest(RouteOrderRequest request)
    {
        var errors = new List<string>();

        if (request.Items is null || request.Items.Count == 0)
        {
            errors.Add("Order must include at least one line item.");
        }

        if (!TryParseZip(request.CustomerZip, out _))
        {
            errors.Add("Order must include a valid customer_zip.");
        }

        if (request.Items is not null)
        {
            for (var i = 0; i < request.Items.Count; i++)
            {
                var item = request.Items[i];

                if (string.IsNullOrWhiteSpace(item.ProductCode))
                {
                    errors.Add($"Line item {i + 1} must include a valid product_code.");
                }

                if (item.Quantity <= 0)
                {
                    errors.Add($"Line item {i + 1} must include a quantity greater than 0.");
                }
            }
        }

        return errors;
    }

    private static ItemContextResult BuildItemContexts(
        RouteOrderRequest request,
        IReadOnlyDictionary<string, Product> productLookup)
    {
        var items = new List<RouteItemContext>();
        var errors = new List<string>();

        for (var i = 0; i < request.Items.Count; i++)
        {
            var requestItem = request.Items[i];
            if (!productLookup.TryGetValue(requestItem.ProductCode, out var product))
            {
                errors.Add($"Unknown product_code: {requestItem.ProductCode}.");
                continue;
            }

            items.Add(new RouteItemContext(
                i,
                requestItem.ProductCode,
                requestItem.Quantity,
                NormalizeCategory(product.Category)));
        }

        return new ItemContextResult(items, errors);
    }

    private static SupplierContext BuildSupplierContext(
        Supplier supplier,
        IReadOnlyList<RouteItemContext> items,
        string customerZip,
        bool orderAllowsMail)
    {
        var supportedCategories = supplier.ProductCategories
            .Select(NormalizeCategory)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var canServeLocally = ZipMatches(supplier.ServiceZips, customerZip);
        ulong coveredItemMask = 0;
        ulong localItemMask = 0;

        foreach (var item in items)
        {
            if (!supportedCategories.Contains(item.Category))
            {
                continue;
            }

            var itemBit = 1UL << item.Index;
            if (canServeLocally)
            {
                // If the supplier can serve locally, we consider that strictly better than mail service, 
                // so we mark all covered items as local regardless of the supplier's mail order capability.
                coveredItemMask |= itemBit;
                localItemMask |= itemBit;
                continue;
            }

            if (orderAllowsMail && supplier.CanMailOrder)
            {
                coveredItemMask |= itemBit;
            }
        }

        return new SupplierContext(
            supplier,
            coveredItemMask,
            localItemMask,
            ParseRating(supplier.CustomerSatisfactionScore));
    }

    private static List<string> FindUncoveredItemErrors(
        IReadOnlyList<RouteItemContext> items,
        IReadOnlyList<SupplierContext> suppliers)
    {
        var errors = new List<string>();

        foreach (var item in items)
        {
            var itemBit = 1UL << item.Index;
            if (suppliers.Any(supplier => (supplier.CoveredItemMask & itemBit) != 0))
            {
                continue;
            }

            errors.Add($"No supplier can fulfill product_code {item.ProductCode} for customer_zip.");
        }

        return errors;
    }

    private static List<SupplierRoute> BuildRoutingDecision(
        IReadOnlyList<RouteItemContext> items,
        IReadOnlyList<SupplierContext> suppliers)
    {
        // Assume items.Count is at most 63 based on earlier validation.
        // We'll use a bitmask to represent all subsets of items, where the i-th bit corresponds to the i-th item in the list.
        var fullMask = (1UL << items.Count) - 1;

        var singleShipmentRoute = TryBuildSingleShipmentRoute(items, suppliers, fullMask);
        if (singleShipmentRoute is not null)
        {
            return [singleShipmentRoute];
        }

        // We'll need to consider multi-shipment plans across multiple suppliers, which is a more complex problem. 
        // The approach is to use dynamic programming to build up the best routing plan for each subset of items, 
        // starting from the smallest subsets (individual items) and working up to the full set of items. 
        // For each subset of items, we consider all suppliers that can fulfill that subset in a single shipment, 
        // and combine that with the best known plan for the complementary subset of items.
        var bestSupplierBySubset = new Dictionary<ulong, SubsetShipment>();

        for (ulong subsetMask = 1; subsetMask <= fullMask; subsetMask++)
        {
            SubsetShipment? bestForSubset = null;

            foreach (var supplier in suppliers)
            {
                if ((supplier.CoveredItemMask & subsetMask) != subsetMask)
                {
                    // Already determined that this supplier can't fulfill the entire subset, so skip it
                    continue;
                }

                var shipment = BuildSubsetShipment(supplier, items, subsetMask);
                if (IsBetterSubsetShipment(shipment, bestForSubset))
                {
                    bestForSubset = shipment;
                }
            }

            if (bestForSubset is not null)
            {
                bestSupplierBySubset[subsetMask] = bestForSubset;
            }
        }

        var bestPlanByMask = new Dictionary<ulong, RoutingPlan>
        {
            [0UL] = new RoutingPlan([], 0, 0, 0)
        };

        for (ulong mask = 1; mask <= fullMask; mask++)
        {
            // Find the best overall routing plan for this subset of items by enumerating all possible ways to
            // split it into two subsets: one subset that we fulfill with a single supplier (for which we have precomputed
            // the best option in bestSupplierBySubset), and the complementary subset that we fulfill with the best overall
            // plan we've already computed (bestPlanByMask).
            RoutingPlan? bestPlan = null;

            for (var subsetMask = mask; subsetMask > 0; subsetMask = (subsetMask - 1) & mask)
            {
                if (!bestSupplierBySubset.TryGetValue(subsetMask, out var subsetShipment))
                {
                    // Some combinations of items cannot be fulfilled by any SINGLE supplier,
                    // so we won't be able to build a plan that includes this subset.
                    continue;
                }

                var remainingMask = mask ^ subsetMask;
                if (!bestPlanByMask.TryGetValue(remainingMask, out var remainingPlan))
                {
                    // If we can't fulfill the remaining items, then we won't be able to build a plan for this combination. 
                    continue;
                }

                var candidateShipments = remainingPlan.Shipments
                    .Append(subsetShipment)
                    .OrderBy(shipment => shipment.Supplier.Supplier.SupplierId, StringComparer.Ordinal)
                    .ToList();

                var candidatePlan = new RoutingPlan(
                    candidateShipments,
                    remainingPlan.TotalRating + subsetShipment.Supplier.Rating * subsetShipment.Items.Count,
                    remainingPlan.LocalItemCount + subsetShipment.LocalItemCount,
                    remainingPlan.TotalItemCount + subsetShipment.Items.Count);

                if (IsBetterRoutingPlan(candidatePlan, bestPlan))
                {
                    bestPlan = candidatePlan;
                }
            }

            if (bestPlan is not null)
            {
                bestPlanByMask[mask] = bestPlan;
            }
        }

        if (!bestPlanByMask.TryGetValue(fullMask, out var finalPlan))
        {
            return [];
        }

        return finalPlan.Shipments
            .Select(shipment => new SupplierRoute
            {
                SupplierId = shipment.Supplier.Supplier.SupplierId,
                SupplierName = shipment.Supplier.Supplier.SupplierName,
                Items = shipment.Items
                    .OrderBy(item => item.ProductCode, StringComparer.OrdinalIgnoreCase)
                    .ToList()
            })
            .ToList();
    }

    private static SupplierRoute? TryBuildSingleShipmentRoute(
        IReadOnlyList<RouteItemContext> items,
        IReadOnlyList<SupplierContext> suppliers,
        ulong fullMask)
    {
        // Optimistic fast-path: if one supplier can handle all items, return the best single-shipment plan.
        SubsetShipment? bestSingleShipment = null;
        foreach (var supplier in suppliers)
        {
            if ((supplier.CoveredItemMask & fullMask) != fullMask)
            {
                continue;
            }

            var shipment = BuildSubsetShipment(supplier, items, fullMask);
            if (IsBetterSubsetShipment(shipment, bestSingleShipment))
            {
                bestSingleShipment = shipment;
            }
        }

        if (bestSingleShipment is null)
        {
            return null;
        }

        return new SupplierRoute
        {
            SupplierId = bestSingleShipment.Supplier.Supplier.SupplierId,
            SupplierName = bestSingleShipment.Supplier.Supplier.SupplierName,
            Items = bestSingleShipment.Items
                .OrderBy(item => item.ProductCode, StringComparer.OrdinalIgnoreCase)
                .ToList()
        };
    }

    private static SubsetShipment BuildSubsetShipment(
        SupplierContext supplier,
        IReadOnlyList<RouteItemContext> items,
        ulong subsetMask)
    {
        var routedItems = new List<RoutedItem>();
        var localItemCount = 0;

        foreach (var item in items)
        {
            var itemBit = 1UL << item.Index;
            if ((subsetMask & itemBit) == 0)
            {
                continue;
            }

            var isLocal = (supplier.LocalItemMask & itemBit) != 0;
            if (isLocal)
            {
                localItemCount++;
            }

            routedItems.Add(new RoutedItem
            {
                ProductCode = item.ProductCode,
                Quantity = item.Quantity,
                Category = item.Category,
                FulfillmentMode = isLocal ? "local" : "mail"
            });
        }

        return new SubsetShipment(supplier, routedItems, localItemCount);
    }

    private static bool IsBetterSubsetShipment(SubsetShipment candidate, SubsetShipment? current)
    {
        if (current is null)
        {
            return true;
        }

        // See IsBetterRoutingPlan for the rationale behind this ordering of criteria,
        // which is similar but not identical to the criteria for comparing complete routing plans. 
        var ratingDifference = candidate.Supplier.Rating - current.Supplier.Rating;
        if (Math.Abs(ratingDifference) > SimilarRatingThreshold)
        {
            return ratingDifference > 0;
        }

        if (candidate.LocalItemCount != current.LocalItemCount)
        {
            return candidate.LocalItemCount > current.LocalItemCount;
        }

        if (ratingDifference != 0)
        {
            return ratingDifference > 0;
        }

        return string.CompareOrdinal(candidate.Supplier.Supplier.SupplierId, current.Supplier.Supplier.SupplierId) < 0;
    }

    private static bool IsBetterRoutingPlan(RoutingPlan candidate, RoutingPlan? current)
    {
        if (current is null)
        {
            return true;
        }

        if (candidate.Shipments.Count != current.Shipments.Count)
        {
            // Customer Experience: prefer fewer shipments
            return candidate.Shipments.Count < current.Shipments.Count;
        }

        var candidateAverageRating = candidate.TotalItemCount == 0 ? 0 : candidate.TotalRating / candidate.TotalItemCount;
        var currentAverageRating = current.TotalItemCount == 0 ? 0 : current.TotalRating / current.TotalItemCount;
        var ratingDifference = candidateAverageRating - currentAverageRating;

        // Quality: If the average ratings are not similar (diff>1), prefer the one with the higher average rating. 
        if (Math.Abs(ratingDifference) > SimilarRatingThreshold)
        {
            return ratingDifference > 0;
        }

        // Geographic preference: If the average ratings are similar, prefer the one that fulfills more items locally.
        if (candidate.LocalItemCount != current.LocalItemCount)
        {
            return candidate.LocalItemCount > current.LocalItemCount;
        }

        if (ratingDifference != 0)
        {
            // Quality: even if similar, we'll go with the one with the slightly higher average rating if
            // same geographic preference score.
            return ratingDifference > 0;
        }

        // If all things equal, default with the deterministic tie-breaker based on supplier IDs in the shipments.
        // This ensures that we always produce the same routing decision for the same input, which is important for testing and reliability.
        var candidateKey = string.Join('|', candidate.Shipments.Select(shipment => shipment.Supplier.Supplier.SupplierId));
        var currentKey = string.Join('|', current.Shipments.Select(shipment => shipment.Supplier.Supplier.SupplierId));
        return string.CompareOrdinal(candidateKey, currentKey) < 0;
    }

    private static string NormalizeCategory(string category)
    {
        return category.Trim().ToLowerInvariant();
    }

    private static bool ZipMatches(string serviceZips, string customerZip)
    {
        if (!TryParseZip(customerZip, out var customerZipValue))
        {
            return false;
        }

        var entries = serviceZips.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        // Design convention: this special range is a mail-order-only marker and should never count as local coverage.
        if (entries.Any(IsMailOnlyCoverageMarker))
        {
            return false;
        }

        foreach (var entry in entries)
        {
            if (entry.Contains('-', StringComparison.Ordinal))
            {
                var rangeParts = entry.Split('-', 2, StringSplitOptions.TrimEntries);
                if (rangeParts.Length != 2 ||
                    !TryParseZip(rangeParts[0], out var rangeStart) ||
                    !TryParseZip(rangeParts[1], out var rangeEnd))
                {
                    continue;
                }

                if (customerZipValue >= Math.Min(rangeStart, rangeEnd) && customerZipValue <= Math.Max(rangeStart, rangeEnd))
                {
                    return true;
                }

                continue;
            }

            if (TryParseZip(entry, out var exactZip) && exactZip == customerZipValue)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsMailOnlyCoverageMarker(string serviceZipEntry)
    {
        // TODO: Confirm this is the intended design convention for indicating mail-order-only coverage in the supplier data.
        // Without this check the suppliers with this value will match ALL orders as LOCAL!
        return string.Equals(serviceZipEntry.Trim(), "00100-99999", StringComparison.Ordinal);
    }

    private static bool TryParseZip(string zip, out int value)
    {
        return int.TryParse(zip.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    private static double ParseRating(string? rawRating)
    {
        if (double.TryParse(rawRating, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedRating))
        {
            return parsedRating;
        }

        return 0;  // "no ratings yet" treat as 0
    }

    private sealed record RouteItemContext(int Index, string ProductCode, int Quantity, string Category);

    private sealed record ItemContextResult(List<RouteItemContext> Items, List<string> Errors);

    private sealed record SupplierContext(Supplier Supplier, ulong CoveredItemMask, ulong LocalItemMask, double Rating);

    private sealed record SubsetShipment(SupplierContext Supplier, List<RoutedItem> Items, int LocalItemCount);

    private sealed record RoutingPlan(List<SubsetShipment> Shipments, double TotalRating, int LocalItemCount, int TotalItemCount);
}
