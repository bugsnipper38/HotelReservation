using Hotel.Core.Services;
using Microsoft.EntityFrameworkCore;
using System.Windows;
using System.Windows.Controls;

namespace Hotel.Admin;
public partial class MainWindow : Window
{
    private bool deconnexion;
    public MainWindow(IDbContextFactory<HotelDbContext> factory,SessionUtilisateur session,IPasswordService passwords,IReservationService reservations,SejourService sejours,AlerteService alertes)
    {
        InitializeComponent();
        var user=session.Identite ?? throw new InvalidOperationException("Connexion requise.");
        void Lien(string titre,Action? action=null)
        {
            var b=new Button{Content=action==null?titre+" · à venir":titre,IsEnabled=action!=null};
            b.Click+=(_,_)=>action?.Invoke();MenuPanel.Children.Add(b);
        }
        void Module<T>(string titre) where T:class,new() => Lien(titre,()=>Page.Content=new ListeView<T>(factory,user,passwords,titre));
        Lien("Tableau de bord",()=>Page.Content=new TableauDeBord(factory));
        if(user.Role=="Admin") Module<Utilisateur>("Utilisateurs");
        Module<Client>("Clients");Module<TypeChambre>("Types de chambres");Module<Chambre>("Chambres");
        var badge=new Button();
        async Task Compteur()=>badge.Content=$"Alertes ({await alertes.NonLuesAsync()})";
        var docs=new DocumentsSejour(factory,((App)Application.Current).Services,message=>Notification.Text=message);
        var ops=new OperationsHotel(factory,reservations,sejours,alertes,user,Compteur,docs);
        Lien("Réservations",()=>Page.Content=ops.Reservations());Lien("Paiements",()=>Page.Content=ops.Paiements());
        badge.Click+=(_,_)=>Page.Content=ops.Alertes();MenuPanel.Children.Add(badge);
        Lien("Historique des emails",()=>Page.Content=ops.Emails());
        async Task Rafraichir(){await Compteur();if(Page.Content is ListeView<AlerteVue> vue)await vue.ActualiserAsync();}
        var app=(App)Application.Current;app.AlertesActualisees+=Rafraichir;
        Loaded+=async(_,_)=>await Compteur();Closed+=(_,_)=>app.AlertesActualisees-=Rafraichir;
        Lien("Déconnexion",()=>{deconnexion=true;session.Identite=null;Close();((App)Application.Current).Connexion();});
        Page.Content=new TableauDeBord(factory);
        Closed+=async(_,_)=>{if(!deconnexion)await app.FermerAsync();};
    }
}
