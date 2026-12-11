using ClosedXML.Excel;
using CsvHelper;
using CsvHelper.Configuration;
using System.Globalization;
using System.Text;

namespace Hotel.Core.Services;

public interface IExportService
{
    Task ExportCsvAsync<T>(IEnumerable<T> lignes, Stream destination);
    void ExportExcel<T>(IEnumerable<T> lignes, Stream destination);
}
public sealed class ExportService : IExportService
{
    internal static CsvConfiguration FormatCsv() => new(CultureInfo.GetCultureInfo("fr-FR"))
    {
        Delimiter = ";", PrepareHeaderForMatch = args => args.Header.Trim().ToLowerInvariant()
    };

    public async Task ExportCsvAsync<T>(IEnumerable<T> lignes, Stream destination)
    {
        await using var writer = new StreamWriter(destination,new UTF8Encoding(true),1024,true);
        using var csv = new CsvWriter(writer,FormatCsv());
        await csv.WriteRecordsAsync(lignes);
    }

    public void ExportExcel<T>(IEnumerable<T> lignes, Stream destination)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Données");
        sheet.Cell(1,1).InsertTable(lignes);
        sheet.Columns().AdjustToContents();
        workbook.SaveAs(destination);
    }
}
