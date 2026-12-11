using CommunityToolkit.Mvvm.Input;
using Hotel.Core.Services;
using Microsoft.EntityFrameworkCore;
using System.Windows;
using System.Windows.Controls;

namespace Hotel.Admin;
internal class FenetreSaisie : Window
{
    internal readonly StackPanel Panneau=new(){Margin=new Thickness(20)};
    private bool occupe;
    internal FenetreSaisie(string titre){
        Title=titre;Width=530;Height=640;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Content=new ScrollViewer{Content=Panneau,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        Closing+=(_,e)=>e.Cancel=occupe;
    }
    internal T Champ<T>(string label,T controle) where T:Control{
        Panneau.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,8,0,2)});Panneau.Children.Add(controle);return controle;
    }
    internal TextBox Texte(string label,string valeur="")=>Champ(label,new TextBox{Text=valeur});
    internal ComboBox Choix(string label,System.Collections.IEnumerable valeurs,string propriete="")=>
        Champ(label,new ComboBox{ItemsSource=valeurs,DisplayMemberPath=propriete,SelectedIndex=0});
    internal void Bouton(string titre,Func<Task> action,bool fermer=false){
        Panneau.Children.Add(new Button{Content=titre,Command=new AsyncRelayCommand(async()=>{
            occupe=true;Panneau.IsEnabled=false;
            try{await action();if(fermer){occupe=false;DialogResult=true;}}
            catch(Exception ex){App.Signaler(ex);}
            finally{occupe=false;Panneau.IsEnabled=true;}
        })});
    }
    internal void Valider(Func<Task> action)=>Bouton("Enregistrer",action,true);
}
internal sealed class FormulaireSejour(IDbContextFactory<HotelDbContext> factory,IReservationService reservations,
    SejourService sejours,Identite user,ReservationVue? reservation):FenetreSaisie(reservation==null?"Nouvelle réservation":"Modifier le séjour")
{
    internal ReservationCreee? Creee {get;private set;}
    private sealed record ClientChoix(int Id,string Nom);
    private sealed record Offre(int Id,string Libelle);
    internal async Task InitialiserAsync()
    {
        await using var db=await factory.CreateDbContextAsync();
        var clients=await db.ClientRows.OrderBy(x=>x.Nom).ThenBy(x=>x.Prenom).Select(x=>new ClientChoix(x.Id,x.Nom+" "+x.Prenom+" · "+x.Email)).ToListAsync();
        var client=Choix("Client (saisir le début du nom)",clients,"Nom");client.IsEditable=true;client.IsTextSearchEnabled=true;
        if(reservation!=null){client.SelectedItem=clients.Single(x=>x.Id==reservation.ClientId);client.IsEnabled=false;}
        var arrivee=Champ("Arrivée",new DatePicker{SelectedDate=reservation?.Arrivee.ToDateTime(TimeOnly.MinValue)??DateTime.Today});
        var depart=Champ("Départ",new DatePicker{SelectedDate=reservation?.Depart.ToDateTime(TimeOnly.MinValue)??DateTime.Today.AddDays(1)});
        var adultes=Texte("Adultes",(reservation?.Adultes??1).ToString());var enfants=Texte("Enfants",(reservation?.Enfants??0).ToString());
        var chambres=new ComboBox{DisplayMemberPath="Libelle"};
        (DateOnly debut,DateOnly fin) Dates(){
            if(arrivee.SelectedDate is not DateTime a||depart.SelectedDate is not DateTime d||d<=a)throw new ArgumentException("Le départ doit suivre l’arrivée.");
            return(DateOnly.FromDateTime(a),DateOnly.FromDateTime(d));
        }
        Bouton("Rechercher les chambres disponibles",async()=>{
            var (a,d)=Dates();
            var libres=await reservations.GetChambresDisponiblesAsync(a,d,reservation?.Id??0);
            var prix=new Dictionary<int,decimal>();var offres=new List<Offre>();
            foreach(var c in libres){
                if(!prix.TryGetValue(c.TypeChambreId,out var total))prix[c.TypeChambreId]=total=await reservations.CalculerMontant(c.TypeChambreId,a,d);
                offres.Add(new(c.Id,$"{c.Numero} · {total:N2}"));
            }
            chambres.ItemsSource=offres;chambres.SelectedItem=offres.FirstOrDefault(x=>x.Id==reservation?.ChambreId)??offres.FirstOrDefault();
            if(offres.Count==0)MessageBox.Show("Aucune chambre disponible sur cette période.");
        });
        Champ("Chambre et montant du séjour",chambres);
        arrivee.SelectedDateChanged+=(_,_)=>chambres.ItemsSource=null;depart.SelectedDateChanged+=(_,_)=>chambres.ItemsSource=null;
        Valider(async()=>{
            var (a,d)=Dates();
            if(client.SelectedItem is not ClientChoix c)throw new ArgumentException("Choisissez un client.");
            if(chambres.SelectedItem is not Offre offre)throw new ArgumentException("Recherchez puis sélectionnez une chambre disponible.");
            if(!int.TryParse(adultes.Text,out var ad)||!int.TryParse(enfants.Text,out var en))throw new ArgumentException("Saisissez des nombres entiers de voyageurs.");
            if(reservation!=null)await sejours.ModifierAsync(reservation.Id,offre.Id,a,d,ad,en,user);
            else Creee=await reservations.CreerReservationAsync(c.Id,offre.Id,a,d,ad,en,user.Id);
        });
    }
}
