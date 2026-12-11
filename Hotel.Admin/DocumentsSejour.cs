using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Hotel.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace Hotel.Admin;
internal sealed class DocumentsSejour(IDbContextFactory<HotelDbContext> factory,IServiceProvider services,Action<string> informer)
{
    private async Task<(BonReservation bon,string nomHotel)> LireAsync(int id)
    {
        await using var db=await factory.CreateDbContextAsync();
        var ligne=await (from r in Lectures.Reservations(db) join c in db.ClientRows on r.ClientId equals c.Id
            where r.Id==id select new {r.Code,r.Client,c.Email,r.Chambre,r.Arrivee,r.Depart,r.Montant,r.TotalPaye}).SingleAsync();
        var config=services.GetRequiredService<IConfiguration>();
        return (new(ligne.Code,ligne.Client,ligne.Email,ligne.Chambre,ligne.Arrivee,ligne.Depart,ligne.Montant,config["Hotel:Devise"]??"",ligne.TotalPaye),config["Hotel:Nom"]??"Hôtel");
    }
    private byte[] Pdf(BonReservation bon){
        var data=services.GetRequiredService<IPdfService>().Generer(bon);
        Log.Information("Bon PDF généré pour {Code}",bon.Code);return data;
    }
    internal void Envoyer(int id,bool creation)
    {
        var app=(App)Application.Current;
        async Task Envoi(){
            try{
                await Task.Run(async()=>{
                    using var scope=services.CreateScope();
                    var (bon,hotel)=await LireAsync(id);
                    var fichier=new PieceJointe(bon.Code+".pdf",Pdf(bon));
                    await scope.ServiceProvider.GetRequiredService<IEmailService>().SendAsync(bon.Email,$"{hotel} · Confirmation {bon.Code}",
                        $"Bonjour {bon.Client},\n\nVotre réservation du {bon.Arrivee:dd/MM/yyyy} au {bon.Depart:dd/MM/yyyy} est enregistrée. Votre bon est joint à cet email.\n\n{hotel}",fichier,id);
                });
                informer("Confirmation envoyée.");
            }catch(Exception ex){Log.Warning(ex,"Confirmation impossible pour {Id}",id);
                informer(creation?"Réservation créée, mais l’email n’a pas pu être envoyé.":"L’email de confirmation n’a pas pu être envoyé.");}
        }
        app.SuivreEnvoi(Envoi());informer("Envoi de la confirmation en cours…");
    }
    internal async Task<UIElement> DetailAsync(ReservationVue r,UIElement paiements)
    {
        var root=new DockPanel();var bande=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(10)};
        DockPanel.SetDock(bande,Dock.Top);root.Children.Add(bande);
        var png=await Task.Run(()=>services.GetRequiredService<IQrCodeService>().Generer(r.Code));
        using var flux=new MemoryStream(png);var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
        image.StreamSource=flux;image.EndInit();image.Freeze();
        bande.Children.Add(new Image{Source=image,Width=110,Height=110});var actions=new StackPanel();bande.Children.Add(actions);
        void Bouton(string titre,Func<Task> agir){
            var b=new Button{Content=titre};b.Click+=async(_,_)=>{b.IsEnabled=false;try{await agir();}catch(Exception ex){App.Signaler(ex);}finally{b.IsEnabled=true;}};
            actions.Children.Add(b);
        }
        Bouton("Enregistrer l’image",async()=>{
            var chemin=Fichiers.Destination(r.Code,"png");if(chemin!=null)await File.WriteAllBytesAsync(chemin,png);
        });
        Bouton("Éditer le bon PDF",async()=>{
            var chemin=Fichiers.Destination(r.Code,"pdf");if(chemin==null)return;
            var (bon,_)=await LireAsync(r.Id);var pdf=await Task.Run(()=>Pdf(bon));
            await Fichiers.EcrireAsync(chemin,s=>s.WriteAsync(pdf).AsTask());Process.Start(new ProcessStartInfo(chemin){UseShellExecute=true});
        });
        Bouton("Envoyer la confirmation par email",()=>{Envoyer(r.Id,false);return Task.CompletedTask;});
        root.Children.Add(paiements);return root;
    }
}
internal sealed class EmailVue
{
    public int Id {get;set;}
    public DateTime Date {get;set;}
    public string Destinataire {get;set;}="";
    public string Sujet {get;set;}="";
    public string Statut {get;set;}="";
    public string? Erreur {get;set;}
}
