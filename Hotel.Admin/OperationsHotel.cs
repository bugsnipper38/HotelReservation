using Hotel.Core.Services;
using Microsoft.EntityFrameworkCore;
using System.Windows;
using System.Windows.Controls;

namespace Hotel.Admin;

internal sealed class OperationsHotel(IDbContextFactory<HotelDbContext> factory, IReservationService reservations,
    SejourService sejours,AlerteService alertes,Identite user,Func<Task> compteur,DocumentsSejour documents)
{
    private static readonly string[] Modes=["Especes","Carte","Virement","Cheque"];
    private static ComboBox Filtre(Panel panel,string titre,params string[] options)
    {
        var combo=new ComboBox{ItemsSource=new[]{titre}.Concat(options),SelectedIndex=0,Margin=new Thickness(4)};
        panel.Children.Add(combo);return combo;
    }
    public ListeView<ReservationVue> Reservations()
    {
        var v=new ListeView<ReservationVue>(factory,"Réservations",["Code","Client","Chambre","Type","Arrivee","Depart","Statut","Montant","TotalPaye"],["Code","Client","Chambre"]);
        v.ActiverTransferts(factory,"Réservations");
        var statut=Filtre(v.Filtres,"Tous les statuts","EnAttente","Confirmee","EnCours","Terminee","Annulee");
        var debut=new DatePicker{Width=130};var fin=new DatePicker{Width=130};
        v.Filtres.Children.Add(new TextBlock{Text="Arrivée du"});v.Filtres.Children.Add(debut);v.Filtres.Children.Add(new TextBlock{Text="au"});v.Filtres.Children.Add(fin);
        v.Source(db=>{
            var q=Lectures.Reservations(db);
            if(statut.SelectedIndex>0){var s=statut.Text;q=q.Where(x=>x.Statut==s);}
            if(debut.SelectedDate is DateTime d){var date=DateOnly.FromDateTime(d);q=q.Where(x=>x.Arrivee>=date);}
            if(fin.SelectedDate is DateTime f){var date=DateOnly.FromDateTime(f);q=q.Where(x=>x.Arrivee<=date);}
            return q;
        });
        async Task Editer(ReservationVue? r){
            if(r?.Statut is "Annulee" or "Terminee")throw new ArgumentException("Ce séjour est clôturé.");
            var form=new FormulaireSejour(factory,reservations,sejours,user,r){Owner=Window.GetWindow(v)};
            await form.InitialiserAsync();form.ShowDialog();if(form.Creee is { } creee)documents.Envoyer(creee.Id,true);await compteur();
        }
        v.Action("Nouvelle réservation",()=>Editer(null));v.Action("Modifier",()=>Editer(v.Selection()));
        foreach(var cible in new[]{"Confirmee","EnCours","Terminee","Annulee"}){
            v.Action(cible switch{"Confirmee"=>"Confirmer","EnCours"=>"Enregistrer l’arrivée","Terminee"=>"Terminer",_=>"Annuler"},async()=>{
                var r=v.Selection();if(cible=="Annulee" && MessageBox.Show($"Annuler {r.Code} ?","Confirmation",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                await sejours.TransitionAsync(r.Id,cible,user);
            });
        }
        v.Action("Fiche et paiements",async()=>{
            var r=v.Selection();new Window{Title=r.Code,Width=970,Height=580,Owner=Window.GetWindow(v),Content=await documents.DetailAsync(r,Paiements(r.Id))}.ShowDialog();
        });
        return v;
    }

    public ListeView<PaiementVue> Paiements(int? reservation=null)
    {
        var v=new ListeView<PaiementVue>(factory,"Paiements",["Code","Client","Reference","Mode","Montant","Statut","Date"],["Code","Client","Reference"]);
        v.ActiverTransferts(factory,"Paiements");
        var mode=Filtre(v.Filtres,"Tous les modes",Modes);var statut=Filtre(v.Filtres,"Tous les statuts","Valide","Rembourse","Refuse","EnAttente");
        v.Source(db=>{
            var q=Lectures.Paiements(db);
            if(reservation.HasValue)q=q.Where(x=>x.ReservationId==reservation.Value);
            if(mode.SelectedIndex>0){var s=mode.Text;q=q.Where(x=>x.Mode==s);}
            if(statut.SelectedIndex>0){var s=statut.Text;q=q.Where(x=>x.Statut==s);}return q;
        });
        if(reservation is int id){
            var resume=new TextBlock{Margin=new Thickness(6)};v.Filtres.Children.Add(resume);
            v.ActualiserEntete=async()=>{
                await using var db=await factory.CreateDbContextAsync();var r=await Lectures.Reservations(db).SingleAsync(x=>x.Id==id);
                resume.Text=$"{r.Code} · {r.Client} · Chambre {r.Chambre} · Total {r.Montant:N2} · Payé {r.TotalPaye:N2} · Reste {r.Montant-r.TotalPaye:N2}";
            };
        }
        v.Action("Ajouter un paiement",async()=>{
            await using var db=await factory.CreateDbContextAsync();
            var q=Lectures.Reservations(db);
            if(reservation.HasValue)q=q.Where(x=>x.Id==reservation.Value);
            var choix=await q.OrderByDescending(x=>x.Id).ToListAsync();
            var form=new FenetreSaisie("Nouveau paiement"){Owner=Window.GetWindow(v)};
            var liste=form.Choix("Réservation",choix,"Code");var resume=new TextBlock();form.Panneau.Children.Add(resume);
            void Solde(){if(liste.SelectedItem is ReservationVue r)resume.Text=$"{r.Client} · Total {r.Montant:N2} · Payé {r.TotalPaye:N2} · Reste {r.Montant-r.TotalPaye:N2}";}
            liste.SelectionChanged+=(_,_)=>Solde();Solde();
            var montant=form.Texte("Montant");var moyen=form.Choix("Mode",Modes);var reference=form.Texte("Référence (facultative)");
            form.Valider(async()=>{
                if(liste.SelectedItem is not ReservationVue r || !decimal.TryParse(montant.Text,out var m))throw new ArgumentException("Sélectionnez une réservation et saisissez le montant.");
                await sejours.PayerAsync(r.Id,m,(string)moyen.SelectedItem,reference.Text.Trim(),user);
            });form.ShowDialog();
        });
        v.Action("Rembourser",async()=>{var p=v.Selection();if(MessageBox.Show($"Rembourser {p.Montant:N2} ?","Paiement",MessageBoxButton.YesNo)==MessageBoxResult.Yes)await sejours.RembourserAsync(p.Id,p.ReservationId,user);});
        return v;
    }
    public ListeView<EmailVue> Emails()
    {
        var v=new ListeView<EmailVue>(factory,"Historique des emails",["Date","Destinataire","Sujet","Statut","Erreur"],["Destinataire","Sujet","Erreur"]);
        var filtre=Filtre(v.Filtres,"Tous les statuts","Envoye","Echec");
        v.Source(db=>{
            var q=db.Database.SqlQueryRaw<EmailVue>("SELECT id,date_envoi Date,destinataire,sujet,statut,erreur FROM emails_envoyes");
            if(filtre.SelectedIndex>0){var statut=filtre.Text;q=q.Where(x=>x.Statut==statut);}return q;
        });
        return v;
    }
    public ListeView<AlerteVue> Alertes()
    {
        var v=new ListeView<AlerteVue>(factory,"Alertes",["Date","Type","Message","Lue"],["Type","Message"]);
        var type=Filtre(v.Filtres,"Tous les types","ArriveeProche","DepartProche","PaiementEnRetard","NouvelleReservation","Maintenance");
        var lue=Filtre(v.Filtres,"Toutes","Non lues","Lues");
        v.Source(db=>{var q=Lectures.Alertes(db);if(type.SelectedIndex>0){var t=type.Text;q=q.Where(x=>x.Type==t);}
            if(lue.SelectedIndex>0){var lu=lue.SelectedIndex==2;q=q.Where(x=>x.Lue==lu);}return q;});
        v.Action("Marquer comme lue",async()=>{await alertes.MarquerAsync(v.Selection().Id);await compteur();});
        v.Action("Tout marquer comme lu",async()=>{await alertes.MarquerAsync(null);await compteur();});return v;
    }
}
