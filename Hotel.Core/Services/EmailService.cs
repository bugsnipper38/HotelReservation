using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Hotel.Core.Services;

public sealed class SmtpOptions
{
    public string Serveur { get; set; } = "";
    public int Port { get; set; }
    public string Utilisateur { get; set; } = "";
    public string MotDePasse { get; set; } = "";
    public string Expediteur { get; set; } = "";
}
public record PieceJointe(string Nom, byte[] Contenu);
public interface IEmailService
{
    Task SendAsync(string destinataire, string sujet, string corps, PieceJointe? pieceJointe = null, int? reservationId = null);
}

public sealed class EmailService(IDbContextFactory<HotelServiceContext> factory, IOptions<SmtpOptions> settings) : IEmailService
{
    public async Task SendAsync(string destinataire, string sujet, string corps, PieceJointe? pieceJointe = null, int? reservationId = null)
    {
        var smtp = settings.Value;
        await using var db = await factory.CreateDbContextAsync();
        try
        {
            using var message = new MimeMessage();
            message.From.Add(MailboxAddress.Parse(smtp.Expediteur));
            message.To.Add(MailboxAddress.Parse(destinataire));
            message.Subject = sujet;
            var body = new BodyBuilder { TextBody = corps };
            if (pieceJointe != null) body.Attachments.Add(pieceJointe.Nom, pieceJointe.Contenu);
            message.Body = body.ToMessageBody();
            using var client = new SmtpClient();
            await client.ConnectAsync(smtp.Serveur, smtp.Port, smtp.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls);
            if (smtp.Utilisateur.Length > 0) await client.AuthenticateAsync(smtp.Utilisateur, smtp.MotDePasse);
            await client.SendAsync(message);
        }
        catch (Exception ex)
        {
            var erreur = ex.Message[..Math.Min(500, ex.Message.Length)];
            await db.Database.ExecuteSqlAsync($"INSERT INTO emails_envoyes(destinataire,sujet,statut,erreur,reservation_id) VALUES(LEFT({destinataire},150),LEFT({sujet},200),'Echec',{erreur},{reservationId})");
            Serilog.Log.Error(ex, "Échec de l’envoi du courriel");
            throw;
        }
        Serilog.Log.Information("Confirmation envoyée pour la réservation {ReservationId}",reservationId);
        await db.Database.ExecuteSqlAsync($"INSERT INTO emails_envoyes(destinataire,sujet,statut,reservation_id) VALUES(LEFT({destinataire},150),LEFT({sujet},200),'Envoye',{reservationId})");
    }
}
