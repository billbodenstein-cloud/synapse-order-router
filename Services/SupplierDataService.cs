using System.Text;
using synapse_order_router.Infrastructure.Csv;
using synapse_order_router.Models;
using synapse_order_router.Services.Interfaces;

namespace synapse_order_router.Services;

public sealed class SupplierDataService : ISupplierDataService
{
    private static readonly string[] PreferredHeaderOrder =
    [
        "supplier_id",
        "supplier_name",
        "service_zips",
        "product_categories",
        "customer_satisfaction_score",
        "can_mail_order"
    ];

    private readonly string _filePath;
    private readonly object _syncLock = new();
    private List<Supplier> _suppliers;

    public SupplierDataService(IWebHostEnvironment environment)
    {
        _filePath = Path.Combine(environment.ContentRootPath, "data", "suppliers.csv");
        _suppliers = LoadFromCsv();
    }

    public IReadOnlyList<Supplier> GetAll()
    {
        lock (_syncLock)
        {
            return _suppliers.ToList();
        }
    }

    public async Task SaveAllAsync(IEnumerable<Supplier> suppliers, CancellationToken cancellationToken = default)
    {
        var incoming = suppliers.ToList();

        var lines = new List<string>
        {
            string.Join(',', PreferredHeaderOrder)
        };

        lines.AddRange(incoming.Select(ToCsvLine));

        await File.WriteAllLinesAsync(_filePath, lines, Encoding.UTF8, cancellationToken);

        lock (_syncLock)
        {
            _suppliers = incoming;
        }
    }

    private List<Supplier> LoadFromCsv()
    {
        if (!File.Exists(_filePath))
        {
            return [];
        }

        var lines = File.ReadAllLines(_filePath);
        if (lines.Length < 2)
        {
            return [];
        }

        var header = CsvLineParser.ParseLine(lines[0]);
        var headerLookup = BuildHeaderLookup(header);
        var suppliers = new List<Supplier>();

        foreach (var line in lines.Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var values = CsvLineParser.ParseLine(line);
            var supplier = new Supplier
            {
                SupplierId = GetValue(values, headerLookup, "supplier_id"),
                SupplierName = GetValue(values, headerLookup, "supplier_name"),
                ServiceZips = GetValue(values, headerLookup, "service_zips"),
                ProductCategories = ParseProductCategories(GetValue(values, headerLookup, "product_categories")),
                CustomerSatisfactionScore = GetValue(values, headerLookup, "customer_satisfaction_score"),
                CanMailOrder = ParseYesNo(GetValue(values, headerLookup, "can_mail_order"))
            };

            suppliers.Add(supplier);
        }

        return suppliers;
    }

    private static Dictionary<string, int> BuildHeaderLookup(IReadOnlyList<string> header)
    {
        var lookup = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < header.Count; i++)
        {
            var normalized = NormalizeHeader(header[i]);
            if (!lookup.ContainsKey(normalized))
            {
                lookup[normalized] = i;
            }
        }

        return lookup;
    }

    private static string NormalizeHeader(string raw)
    {
        return raw.Trim().ToLowerInvariant() switch
        {
            "suplier_name" => "supplier_name",
            "can_mail_order?" => "can_mail_order",
            _ => raw.Trim().ToLowerInvariant()
        };
    }

    private static string GetValue(IReadOnlyList<string> values, IReadOnlyDictionary<string, int> headerLookup, string name)
    {
        if (!headerLookup.TryGetValue(name, out var index))
        {
            return string.Empty;
        }

        if (index < 0 || index >= values.Count)
        {
            return string.Empty;
        }

        return values[index];
    }

    private static bool ParseYesNo(string value)
    {
        return string.Equals(value.Trim(), "y", StringComparison.OrdinalIgnoreCase);
    }

    private static List<string> ParseProductCategories(string rawCategories)
    {
        return rawCategories
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
    }

    private static string ToCsvLine(Supplier supplier)
    {
        var columns = new[]
        {
            supplier.SupplierId,
            supplier.SupplierName,
            supplier.ServiceZips,
            string.Join(", ", supplier.ProductCategories),
            supplier.CustomerSatisfactionScore ?? string.Empty,
            supplier.CanMailOrder ? "y" : "n"
        };

        return string.Join(',', columns.Select(CsvLineParser.EscapeValue));
    }
}
