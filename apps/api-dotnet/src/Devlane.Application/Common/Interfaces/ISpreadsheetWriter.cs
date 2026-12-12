namespace Devlane.Application.Common.Interfaces;

public interface ISpreadsheetWriter
{
    /// <summary>Returns an .xlsx workbook with one sheet. Cell values are written verbatim.</summary>
    byte[] Write(string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows);
}
