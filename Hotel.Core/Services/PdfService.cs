using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Hotel.Core.Services;

public record BonReservation(string Code, string Client, string Email, string Chambre, DateOnly Arrivee,
    DateOnly Depart, decimal Montant, string Devise, decimal TotalPaye=0);
public interface IPdfService { byte[] Generer(BonReservation bon); }

public sealed class PdfService(IQrCodeService qr, Microsoft.Extensions.Configuration.IConfiguration configuration) : IPdfService
{
    public byte[] Generer(BonReservation bon)
    {
        QuestPDF.Settings.License = LicenseType.Community; // Projet universitaire.
        var image = qr.Generer(bon.Code);
        return Document.Create(doc => doc.Page(page => {
            page.Size(PageSizes.A4);
            page.Margin(48);
            page.Content().Column(col => {
                col.Spacing(12);
                col.Item().Text(configuration["Hotel:Nom"] ?? "Hôtel").FontSize(24).Bold();
                col.Item().Text($"Bon de réservation   {bon.Code}").FontSize(16);
                col.Item().Text($"Édité le {DateTime.Now:dd/MM/yyyy à HH:mm}");
                col.Item().Table(table=>{
                    table.ColumnsDefinition(c=>{c.RelativeColumn();c.RelativeColumn(2);});
                    void Ligne(string titre,string valeur){
                        table.Cell().Background("#EDF3F4").Padding(7).Text(titre);
                        table.Cell().BorderBottom(0.5f).BorderColor("#CBD5D7").Padding(7).Text(valeur);
                    }
                    Ligne("Client",bon.Client);Ligne("Email",bon.Email);Ligne("Chambre",bon.Chambre);
                    Ligne("Séjour",$"{bon.Arrivee:dd/MM/yyyy} au {bon.Depart:dd/MM/yyyy}");
                    Ligne("Montant total",$"{bon.Montant:N2} {bon.Devise}");Ligne("Total payé",$"{bon.TotalPaye:N2} {bon.Devise}");
                    Ligne("Reste à payer",$"{bon.Montant-bon.TotalPaye:N2} {bon.Devise}");
                });
                col.Item().Width(120).Image(image);
            });
        })).GeneratePdf();
    }
}
