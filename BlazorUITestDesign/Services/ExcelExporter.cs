using System.Globalization;
using BlazorUITestDesign.Models;
using ClosedXML.Excel;

namespace BlazorUITestDesign.Services;

/// <summary>One column of an export: header text, how to read the value, and an optional Excel number format.</summary>
public sealed record ExcelColumn<T>(string Header, Func<T, object?> Value, string? NumberFormat = null);

/// <summary>
/// Builds .xlsx files in the browser with ClosedXML (MIT). Each sheet gets a bold header row, number formats,
/// a frozen header, an Excel autofilter and column widths. Widths are estimated from the text length instead of
/// ClosedXML's AdjustToContents, which measures with fonts and the browser has no system fonts.
/// </summary>
public sealed class ExcelWorkbookBuilder : IDisposable
{
    private const string Money = "#,##0.00";
    private const string Whole = "#,##0";
    private readonly XLWorkbook _wb = new();

    public ExcelWorkbookBuilder AddSheet<T>(string name, IEnumerable<T> rows, IReadOnlyList<ExcelColumn<T>> columns)
    {
        var ws = _wb.Worksheets.Add(name);
        var widths = columns.Select(c => c.Header.Length).ToArray();

        for (var c = 0; c < columns.Count; c++)
            ws.Cell(1, c + 1).Value = columns[c].Header;

        var r = 1;
        foreach (var item in rows)
        {
            r++;
            for (var c = 0; c < columns.Count; c++)
            {
                var value = columns[c].Value(item);
                var cell = ws.Cell(r, c + 1);
                cell.Value = ToCellValue(value);
                if (columns[c].NumberFormat is { } fmt) cell.Style.NumberFormat.Format = fmt;
                widths[c] = Math.Max(widths[c], DisplayLength(value, columns[c].NumberFormat));
            }
        }

        var header = ws.Range(1, 1, 1, columns.Count);
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#3F51B5");
        if (r > 1) ws.Range(1, 1, r, columns.Count).SetAutoFilter();
        ws.SheetView.FreezeRows(1);
        for (var c = 0; c < columns.Count; c++)
            ws.Column(c + 1).Width = Math.Clamp(widths[c] + 2, 6, 60);
        return this;
    }

    public byte[] ToBytes()
    {
        using var ms = new MemoryStream();
        _wb.SaveAs(ms);
        return ms.ToArray();
    }

    public void Dispose() => _wb.Dispose();

    private static XLCellValue ToCellValue(object? v) => v switch
    {
        null => Blank.Value,
        string s => s,
        int i => i,
        long l => l,
        decimal d => (double)d,
        double d => d,
        bool b => b,
        DateTime dt => dt,
        _ => v.ToString() ?? "",
    };

    private static int DisplayLength(object? v, string? fmt) => v switch
    {
        null => 0,
        decimal d => d.ToString(fmt == Whole ? "N0" : "N2", CultureInfo.InvariantCulture).Length,
        double d => d.ToString("N2", CultureInfo.InvariantCulture).Length,
        _ => v.ToString()?.Length ?? 0,
    };

    // ---- column sets shared by both apps, so their files are identical --------------------

    public static readonly IReadOnlyList<ExcelColumn<Product>> ProductColumns = new ExcelColumn<Product>[]
    {
        new("Id", p => p.Id),
        new("Title", p => p.Title),
        new("Category", p => p.Category),
        new("Brand", p => p.Brand),
        new("SKU", p => p.Sku),
        new("Price", p => p.Price, Money),
        new("Discount %", p => p.DiscountPercentage, Money),
        new("Rating", p => p.Rating, Money),
        new("Stock", p => p.Stock, Whole),
        new("Min order", p => p.MinimumOrderQuantity, Whole),
        new("Stock vs min order", p => p.StockLevel.ToString()),
        new("Status", p => p.AvailabilityStatus),
    };

    public static readonly IReadOnlyList<ExcelColumn<Cart>> CartColumns = new ExcelColumn<Cart>[]
    {
        new("Cart", c => c.Id),
        new("Owner", c => c.UserName),
        new("User id", c => c.UserId),
        new("Products", c => c.TotalProducts, Whole),
        new("Qty", c => c.TotalQuantity, Whole),
        new("Total", c => c.Total, Money),
        new("Saved", c => c.Saved, Money),
        new("After discount", c => c.DiscountedTotal, Money),
    };

    /// <summary>A cart line flattened with its cart id and owner, for the "Lines" sheet.</summary>
    public sealed record CartLine(int CartId, string Owner, CartProduct Line);

    public static readonly IReadOnlyList<ExcelColumn<CartLine>> CartLineColumns = new ExcelColumn<CartLine>[]
    {
        new("Cart", l => l.CartId),
        new("Owner", l => l.Owner),
        new("Product id", l => l.Line.Id),
        new("Product", l => l.Line.Title),
        new("Price", l => l.Line.Price, Money),
        new("Qty", l => l.Line.Quantity, Whole),
        new("Discount %", l => l.Line.DiscountPercentage, Money),
        new("Total", l => l.Line.Total, Money),
        new("After discount", l => l.Line.DiscountedTotal, Money),
    };

    // ---- ready-made workbooks ------------------------------------------------------------

    public static byte[] Products(IEnumerable<Product> products)
    {
        using var b = new ExcelWorkbookBuilder();
        return b.AddSheet("Products", products, ProductColumns).ToBytes();
    }

    public static byte[] Carts(IReadOnlyCollection<Cart> carts)
    {
        using var b = new ExcelWorkbookBuilder();
        var lines = carts.SelectMany(c => c.Products.Select(p => new CartLine(c.Id, c.UserName, p)));
        return b.AddSheet("Carts", carts, CartColumns).AddSheet("Lines", lines, CartLineColumns).ToBytes();
    }

    /// <summary>File name with a local timestamp, e.g. products-20261223-1415.xlsx.</summary>
    public static string FileName(string prefix) => $"{prefix}-{DateTime.Now:yyyyMMdd-HHmm}.xlsx";
}
