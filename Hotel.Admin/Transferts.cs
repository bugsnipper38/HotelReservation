using Hotel.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using Serilog;
using System.IO;
using System.Text;
using System.Windows;

namespace Hotel.Admin;

internal static class Fichiers
{
    internal static string? Destination(string nom,string extension)
    {
        var choix=new SaveFileDialog{FileName=nom,DefaultExt=extension,Filter=$"{extension.ToUpperInvariant()}|*.{extension}"};
        return choix.ShowDialog()==true?choix.FileName:null;
    }
    // Publier uniquement un fichier entièrement écrit.
    internal static async Task EcrireAsync(string chemin,Func<Stream,Task> ecrire)
    {
        string temporaire=Path.Combine(Path.GetDirectoryName(chemin)!,Guid.NewGuid()+".tmp");
        try{
            await using(var flux=new FileStream(temporaire,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
                await ecrire(flux);
            File.Move(temporaire,chemin,true);
        }finally{if(File.Exists(temporaire))File.Delete(temporaire);}
    }
}
internal sealed partial class ListeView<T>
{
    internal void ActiverTransferts(IDbContextFactory<HotelDbContext> factory,string titre,Func<Task>? apresImport=null)
    {
        foreach(var extension in new[]{"xlsx","csv"}){
            Bouton(Actions,extension=="xlsx"?"Exporter Excel":"Exporter CSV",async()=>{
                var chemin=Fichiers.Destination(titre,extension);if(chemin==null)return;
                try{
                    await using var db=await factory.CreateDbContextAsync();
                    var lignes=await vm.Requete(db).ToListAsync();
                    var types=typeof(T)==typeof(Chambre)?await db.TypeChambreRows.ToDictionaryAsync(x=>x.Id,x=>x.Libelle):new Dictionary<int,string>();
                    var service=((App)Application.Current).Services.GetRequiredService<IExportService>();
                    await Task.Run(()=>Fichiers.EcrireAsync(chemin,async flux=>{
                        async Task Ecrire<D>(IEnumerable<D> donnees){
                            if(extension=="csv")await service.ExportCsvAsync(donnees,flux);else service.ExportExcel(donnees,flux);
                        }
                        if(typeof(T)==typeof(Client))await Ecrire(lignes.Cast<Client>().Select(x=>new ClientImport{Nom=x.Nom,Prenom=x.Prenom,Email=x.Email,Telephone=x.Telephone,Adresse=x.Adresse,Ville=x.Ville,Pays=x.Pays,CinPasseport=x.CinPasseport}));
                        else if(typeof(T)==typeof(Chambre))await Ecrire(lignes.Cast<Chambre>().Select(x=>new {Numéro=x.Numero,Étage=x.Etage,Type=types[x.TypeChambreId],x.Statut,x.Notes}));
                        else if(typeof(T)==typeof(ReservationVue))await Ecrire(lignes.Cast<ReservationVue>().Select(x=>new {x.Code,x.Client,x.Chambre,x.Type,Arrivée=x.Arrivee.ToString("dd/MM/yyyy"),Départ=x.Depart.ToString("dd/MM/yyyy"),x.Statut,x.Montant,Payé=x.TotalPaye,Reste=x.Montant-x.TotalPaye}));
                        else await Ecrire(lignes.Cast<PaiementVue>().Select(x=>new {Réservation=x.Code,x.Client,Référence=x.Reference,x.Mode,x.Montant,x.Statut,x.Date}));
                    }));
                    Log.Information("Export {Liste} : {Nombre} lignes vers {Fichier}",titre,lignes.Count,chemin);MessageBox.Show("Export enregistré dans "+chemin);
                }catch(Exception ex){App.Signaler(ex);}
            });
        }
        if(typeof(T)!=typeof(Client))return;
        Bouton(Actions,"Télécharger un modèle CSV",async()=>{
            var chemin=Fichiers.Destination("modele-clients","csv");if(chemin==null)return;
            await File.WriteAllTextAsync(chemin,"nom;prenom;email;telephone;adresse;ville;pays;cinpasseport\r\nExemple;Sara;sara.exemple@example.com;;;Rabat;Maroc;\r\n",new UTF8Encoding(true));
            MessageBox.Show("Modèle enregistré dans "+chemin);
        });
        Bouton(Actions,"Importer",async()=>{
            var choix=new OpenFileDialog{Filter="Clients CSV ou Excel|*.csv;*.xlsx"};if(choix.ShowDialog()!=true)return;
            int total;
            try{
                using var scope=((App)Application.Current).Services.CreateScope();var service=scope.ServiceProvider.GetRequiredService<IImportService>();
                total=await Task.Run(async()=>{await using var flux=File.OpenRead(choix.FileName);
                    return Path.GetExtension(choix.FileName).Equals(".csv",StringComparison.OrdinalIgnoreCase)?await service.ImportCsvAsync(flux):await service.ImportExcelAsync(flux);});
            }catch(Exception ex){Log.Warning(ex,"Import clients annulé");MessageBox.Show($"Import annulé en entier. {ex.Message}");return;}
            Log.Information("Import de {Nombre} clients",total);MessageBox.Show($"{total} client(s) importé(s).");
            if(apresImport!=null)await apresImport();
        });
    }
}
