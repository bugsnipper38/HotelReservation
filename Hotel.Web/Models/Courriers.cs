using Hotel.Core.Services;
using Microsoft.EntityFrameworkCore;
using System.Threading.Channels;
using Serilog;

namespace Hotel.Web.Models;
public sealed class Courriers(IServiceScopeFactory scopes,IConfiguration config):BackgroundService
{
    private readonly Channel<(int Client,int Reservation)> file=Channel.CreateUnbounded<(int,int)>(new(){SingleReader=true});
    public void Ajouter(int client,int reservation)=>file.Writer.TryWrite((client,reservation));
    protected override async Task ExecuteAsync(CancellationToken stop){
        await foreach(var job in file.Reader.ReadAllAsync(stop)){
            try{
                using var scope=scopes.CreateScope();
                await using var db=await scope.ServiceProvider.GetRequiredService<IDbContextFactory<HotelDbContext>>().CreateDbContextAsync(stop);
                var r=await db.Sejours(job.Client).SingleAsync(x=>x.Id==job.Reservation,stop);
                byte[] pdf;
                try{pdf=scope.ServiceProvider.GetRequiredService<IPdfService>().Generer(r.Bon(config["Hotel:Devise"]??""));}
                catch(Exception ex){
                    await db.Database.ExecuteSqlAsync($"INSERT INTO emails_envoyes(destinataire,sujet,statut,erreur,reservation_id) VALUES({r.Email},{r.Code},'Echec',{ex.Message[..Math.Min(500,ex.Message.Length)]},{r.Id})");throw;
                }
                await scope.ServiceProvider.GetRequiredService<IEmailService>().SendAsync(r.Email,"Confirmation "+r.Code,
                    $"Bonjour {r.Client}, votre réservation {r.Code} est enregistrée. Votre bon de réservation est joint à ce message.",
                    new PieceJointe(r.Code+".pdf",pdf),r.Id);
            }catch(Exception ex){Log.Error(ex,"Confirmation web impossible pour {Reservation}",job.Reservation);}
        }
    }
}
