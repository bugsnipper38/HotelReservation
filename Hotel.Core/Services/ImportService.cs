using ClosedXML.Excel;
using CsvHelper;
using Microsoft.EntityFrameworkCore;
using System.Net.Mail;
using System.Text;

namespace Hotel.Core.Services;

public sealed class ClientImport
{
    public string Nom { get; set; } = "";
    public string Prenom { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Telephone { get; set; }
    public string? Adresse { get; set; }
    public string? Ville { get; set; }
    public string? Pays { get; set; }
    public string? CinPasseport { get; set; }
}
public interface IImportService
{
    Task<int> ImportCsvAsync(Stream fichier);
    Task<int> ImportExcelAsync(Stream fichier);
}
public sealed class ImportService(IDbContextFactory<HotelServiceContext> factory) : IImportService
{
    public async Task<int> ImportCsvAsync(Stream fichier)
    {
        using var reader = new StreamReader(fichier,Encoding.UTF8,true,1024,true);
        using var csv = new CsvReader(reader,ExportService.FormatCsv());
        if (!await csv.ReadAsync()) throw new FormatException("En-tête CSV manquant.");
        csv.ReadHeader();
        var headers = csv.HeaderRecord!;
        return await ImporterAsync(headers,Lignes());
        async IAsyncEnumerable<string[]> Lignes()
        {
            while(await csv.ReadAsync()) yield return csv.Parser.Record!.ToArray();
        }
    }

    public async Task<int> ImportExcelAsync(Stream fichier)
    {
        using var workbook=new XLWorkbook(fichier);
        var sheet=workbook.Worksheets.First();
        var largeur=sheet.Row(1).LastCellUsed()?.Address.ColumnNumber ?? 0;
        string[] Lire(int row) => Enumerable.Range(1,largeur).Select(col=>sheet.Cell(row,col).GetFormattedString()).ToArray();
        async IAsyncEnumerable<string[]> Lignes()
        {
            await Task.CompletedTask;
            foreach(var row in sheet.RowsUsed().Skip(1)) yield return Lire(row.RowNumber());
        }
        return await ImporterAsync(Lire(1),Lignes());
    }

    private async Task<int> ImporterAsync(string[] headers,IAsyncEnumerable<string[]> lignes)
    {
        var colonnes=headers.Select((h,i)=>(Nom:h.Trim().Replace("_","").ToLowerInvariant(),Index:i))
            .Where(x=>x.Nom.Length>0).ToDictionary(x=>x.Nom,x=>x.Index);
        foreach(var nom in new[]{"nom","prenom","email"})
            if(!colonnes.ContainsKey(nom)) throw new FormatException($"Colonne obligatoire : {nom}");
        await using var db=await factory.CreateDbContextAsync();
        await using var tx=await db.Database.BeginTransactionAsync();
        int count=0;
        await foreach(var ligne in lignes)
        {
            string? Champ(string nom) => colonnes.TryGetValue(nom,out var index) && index<ligne.Length ? ligne[index].Trim() : null;
            var nom=Champ("nom"); var prenom=Champ("prenom"); var email=Champ("email");
            if(string.IsNullOrWhiteSpace(nom)||string.IsNullOrWhiteSpace(prenom)||!MailAddress.TryCreate(email,out var adresse)||adresse.Address!=email)
                throw new FormatException($"Client invalide à la ligne {count+2}.");
            try{await db.Database.ExecuteSqlAsync($"""
                INSERT INTO clients(nom,prenom,email,telephone,adresse,ville,pays,cin_passeport)
                VALUES({nom},{prenom},{email},{Champ("telephone")},{Champ("adresse")},{Champ("ville")},{Champ("pays") ?? "Maroc"},{Champ("cinpasseport")})
                """);
            }catch(MySqlConnector.MySqlException ex) when(ex.Number==1062){
                throw new FormatException($"Ligne {count+2} : cet email existe déjà ({email}).",ex);
            }
            count++;
        }
        await tx.CommitAsync();
        return count;
    }
}
