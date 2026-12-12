using ClosedXML.Excel;
using Devlane.Application.Common.Interfaces;

namespace Devlane.Infrastructure.Spreadsheets;

public sealed class ClosedXmlSpreadsheetWriter : ISpreadsheetWriter
{
    /// <inheritdoc />
    public byte[] Write(string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(sheetName);
        for (var i = 0; i < headers.Count; i++)
        {
            ws.Cell(1, i + 1).SetValue(headers[i]);
        }
        var row = 2;
        foreach (var values in rows)
        {
            for (var c = 0; c < values.Count; c++)
            {
                ws.Cell(row, c + 1).SetValue(values[c]);
            }
            row++;
        }
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
