using System.Text;
using synapse_order_router.Infrastructure.Csv;
using synapse_order_router.Models;
using synapse_order_router.Services.Interfaces;

namespace synapse_order_router.Services;

public sealed class ProductDataService : IProductDataService
{
    private static readonly string[] PreferredHeaderOrder =
    [
        "product_code",
        "product_name",
        "category"
    ];

    private readonly string _filePath;
    private readonly object _syncLock = new();
    private List<Product> _products;

    public ProductDataService(IWebHostEnvironment environment)
    {
        _filePath = Path.Combine(environment.ContentRootPath, "data", "products.csv");
        _products = LoadFromCsv();
    }

    public IReadOnlyList<Product> GetAll()
    {
        lock (_syncLock)
        {
            return _products.ToList();
        }
    }

    public async Task SaveAllAsync(IEnumerable<Product> products, CancellationToken cancellationToken = default)
    {
        var incoming = products.ToList();

        var lines = new List<string>
        {
            string.Join(',', PreferredHeaderOrder)
        };

        lines.AddRange(incoming.Select(ToCsvLine));

        await File.WriteAllLinesAsync(_filePath, lines, Encoding.UTF8, cancellationToken);

        lock (_syncLock)
        {
            _products = incoming;
        }
    }

    private List<Product> LoadFromCsv()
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
        var products = new List<Product>();

        foreach (var line in lines.Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var values = CsvLineParser.ParseLine(line);
            var product = new Product
            {
                ProductCode = GetValue(values, headerLookup, "product_code"),
                ProductName = GetValue(values, headerLookup, "product_name"),
                Category = GetValue(values, headerLookup, "category")
            };

            products.Add(product);
        }

        return products;
    }

    private static Dictionary<string, int> BuildHeaderLookup(IReadOnlyList<string> header)
    {
        var lookup = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < header.Count; i++)
        {
            var normalized = header[i].Trim().ToLowerInvariant();
            if (!lookup.ContainsKey(normalized))
            {
                lookup[normalized] = i;
            }
        }

        return lookup;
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

    private static string ToCsvLine(Product product)
    {
        var columns = new[]
        {
            product.ProductCode,
            product.ProductName,
            product.Category
        };

        return string.Join(',', columns.Select(CsvLineParser.EscapeValue));
    }
}
