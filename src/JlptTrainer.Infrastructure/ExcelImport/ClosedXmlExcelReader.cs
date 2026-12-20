using System.Xml;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;

namespace JlptTrainer.Infrastructure.ExcelImport;

public class ClosedXmlExcelReader : IExcelReader
{
    public IReadOnlyList<ExcelSheetRow> ReadSheet(Stream fileStream, int sheetIndex = 0, int headerRowIndex = 1)
    {
        try
        {
            // ClosedXML assumes a workbook part exists, even for ZIP files without one.
            // Validate the package first so malformed uploads receive the normal 400 response.
            using var buffer = new MemoryStream();
            fileStream.CopyTo(buffer);
            buffer.Position = 0;
            using (var document = SpreadsheetDocument.Open(buffer, false))
            {
                if (document.WorkbookPart?.Workbook is null)
                    throw new ExcelWorkbookException("Không đọc được file Excel. Hãy chọn file .xlsx hợp lệ.");
            }
            buffer.Position = 0;
            using var workbook = new XLWorkbook(buffer);
            if (sheetIndex >= workbook.Worksheets.Count) return [];
            var sheet = workbook.Worksheet(sheetIndex + 1);
            if (!sheet.CellsUsed(XLCellsUsedOptions.Contents).Any()) return [];

            var headers = new Dictionary<int, string>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var cell in sheet.Row(headerRowIndex).CellsUsed(XLCellsUsedOptions.Contents))
            {
                var name = GetText(cell).Trim();
                if (name.Length == 0) continue;
                if (!names.Add(name)) throw new ExcelWorkbookException($"Tên cột \"{name}\" xuất hiện nhiều lần.");
                headers.Add(cell.Address.ColumnNumber, name);
            }
            if (headers.Count == 0) throw new ExcelWorkbookException("Thiếu tiêu đề cột ở dòng đầu của trang tính.");

            var rows = new List<ExcelSheetRow>();
            foreach (var row in sheet.RowsUsed(XLCellsUsedOptions.Contents).Where(r => r.RowNumber() > headerRowIndex))
            {
                var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                var empty = true;
                foreach (var (column, name) in headers)
                {
                    var value = GetText(row.Cell(column));
                    values[name] = value.Length == 0 ? null : value;
                    if (!string.IsNullOrWhiteSpace(value)) empty = false;
                }
                if (!empty) rows.Add(new ExcelSheetRow(row.RowNumber(), values));
            }
            return rows;
        }
        catch (Exception error) when (error is InvalidDataException or IOException or System.IO.FileFormatException or XmlException or OpenXmlPackageException)
        {
            throw new ExcelWorkbookException("Không đọc được file Excel. Hãy chọn file .xlsx hợp lệ.", error);
        }
    }

    private static string GetText(IXLCell cell)
    {
        if (!cell.HasFormula) return cell.GetFormattedString();
        // Format the saved value in a separate workbook, without recalculating the formula.
        using var scratch = new XLWorkbook();
        var copy = scratch.AddWorksheet().Cell(1, 1);
        copy.Value = cell.CachedValue;
        copy.Style.NumberFormat = cell.Style.NumberFormat;
        return copy.GetFormattedString();
    }
}
