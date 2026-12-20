using ClosedXML.Excel;
using JlptTrainer.Application.Common.Interfaces;

namespace JlptTrainer.Infrastructure.ExcelImport;

public class ClosedXmlExcelTemplateGenerator : IExcelTemplateGenerator
{
    public byte[] Generate(string sheetName, string[] headers, IEnumerable<string[]>? sampleRows = null)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet(sheetName);
        for (var col = 0; col < headers.Length; col++)
        {
            var cell = sheet.Cell(1, col + 1);
            cell.Value = headers[col];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.LightGray;
            sheet.Column(col + 1).Width = headers[col].Contains("Example", StringComparison.OrdinalIgnoreCase) ? 45 : 24;
        }
        if (sampleRows is not null)
        {
            var rowIndex = 2;
            foreach (var row in sampleRows)
            {
                for (var col = 0; col < row.Length; col++) sheet.Cell(rowIndex, col + 1).Value = row[col] ?? string.Empty;
                rowIndex++;
            }
        }
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
