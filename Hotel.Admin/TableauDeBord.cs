using CommunityToolkit.Mvvm.Input;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.WPF;
using Microsoft.EntityFrameworkCore;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Controls.Primitives;

namespace Hotel.Admin;

internal sealed class Indicateurs
{
    public int Reservations {get;set;}
    public int Arrivees {get;set;}
    public int Departs {get;set;}
    public int Occupees {get;set;}
    public int Chambres {get;set;}
    public decimal Revenus {get;set;}
    public int Alertes {get;set;}
}
internal sealed class ValeurGraphique
{
    public string Cle {get;set;}="";
    public decimal Valeur {get;set;}
}
internal sealed class TableauDeBord : UserControl
{
    private readonly IDbContextFactory<HotelDbContext> factory;
    private readonly StackPanel contenu=new(){Margin=new Thickness(4)};
    private readonly AsyncRelayCommand actualiser;
    public TableauDeBord(IDbContextFactory<HotelDbContext> factory)
    {
        this.factory=factory;
        actualiser=new AsyncRelayCommand(async()=>{try{await ChargerAsync();}catch(Exception ex){App.Signaler(ex);}});
        var root=new DockPanel();var haut=new DockPanel();
        var bouton=new Button{Content="Actualiser",Command=actualiser};DockPanel.SetDock(bouton,Dock.Right);haut.Children.Add(bouton);
        haut.Children.Add(new TextBlock{Text="Tableau de bord",FontSize=24});DockPanel.SetDock(haut,Dock.Top);root.Children.Add(haut);
        root.Children.Add(new ScrollViewer{Content=contenu,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});Content=root;
        Loaded+=async(_,_)=>await actualiser.ExecuteAsync(null);
    }
    private async Task ChargerAsync()
    {
        {
            await using var db=await factory.CreateDbContextAsync();
            var jour=DateTime.Today;var mois=new DateTime(jour.Year,jour.Month,1);var debut=mois.AddMonths(-11);var fin=mois.AddMonths(1);
            var chiffres=await db.Database.SqlQuery<Indicateurs>($"""
                SELECT (SELECT COUNT(*) FROM reservations WHERE date_creation >= {jour} AND date_creation < {jour.AddDays(1)}) Reservations,
                (SELECT COUNT(*) FROM reservations WHERE date_arrivee={jour} AND statut<>'Annulee') Arrivees,
                (SELECT COUNT(*) FROM reservations WHERE date_depart={jour} AND statut<>'Annulee') Departs,
                (SELECT COUNT(*) FROM chambres WHERE statut='Occupee') Occupees,(SELECT COUNT(*) FROM chambres) Chambres,
                (SELECT COALESCE(SUM(montant),0) FROM paiements WHERE statut='Valide' AND date_paiement>={mois} AND date_paiement<{fin}) Revenus,
                (SELECT COUNT(*) FROM alertes WHERE lue=0) Alertes
                """).SingleAsync();
            var reservations=await db.Database.SqlQuery<ValeurGraphique>($"""
                SELECT DATE_FORMAT(date_creation,'%Y-%m') Cle,CAST(COUNT(*) AS DECIMAL(20,0)) Valeur FROM reservations
                WHERE date_creation>={debut} AND date_creation<{fin} GROUP BY DATE_FORMAT(date_creation,'%Y-%m')
                """).ToDictionaryAsync(x=>x.Cle,x=>(double)x.Valeur);
            var revenus=await db.Database.SqlQuery<ValeurGraphique>($"""
                SELECT DATE_FORMAT(date_paiement,'%Y-%m') Cle,SUM(montant) Valeur FROM paiements
                WHERE statut='Valide' AND date_paiement>={debut} AND date_paiement<{fin} GROUP BY DATE_FORMAT(date_paiement,'%Y-%m')
                """).ToDictionaryAsync(x=>x.Cle,x=>(double)x.Valeur);
            var statuts=await db.Database.SqlQueryRaw<ValeurGraphique>("SELECT statut Cle,CAST(COUNT(*) AS DECIMAL(20,0)) Valeur FROM chambres GROUP BY statut").ToDictionaryAsync(x=>x.Cle,x=>(double)x.Valeur);
            contenu.Children.Clear();var cartes=new UniformGrid{Columns=4};contenu.Children.Add(cartes);
            void Carte(string label,string valeur){
                var p=new StackPanel();p.Children.Add(new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap});p.Children.Add(new TextBlock{Text=valeur,FontSize=22});
                cartes.Children.Add(new Border{Margin=new Thickness(3),Padding=new Thickness(10),Background=Brushes.AliceBlue,Child=p});
            }
            Carte("Réservations créées aujourd’hui",chiffres.Reservations.ToString());Carte("Arrivées du jour",chiffres.Arrivees.ToString());
            Carte("Départs du jour",chiffres.Departs.ToString());Carte("Chambres occupées / total",$"{chiffres.Occupees} / {chiffres.Chambres}");
            Carte("Taux d’occupation",(chiffres.Chambres==0?0:(double)chiffres.Occupees/chiffres.Chambres).ToString("P1"));
            Carte("Revenus du mois",chiffres.Revenus.ToString("N2"));Carte("Alertes non lues",chiffres.Alertes.ToString());
            var periode=Enumerable.Range(0,12).Select(i=>debut.AddMonths(i)).ToList();
            void Graphique(string titre,string[] labels,double[] valeurs){
                contenu.Children.Add(new TextBlock{Text=titre,FontSize=17,Margin=new Thickness(4,14,0,4)});
                contenu.Children.Add(new CartesianChart{Height=190,Series=new ISeries[]{new ColumnSeries<double>{Values=valeurs,Name=titre}},
                    XAxes=new[]{new Axis{Labels=labels,LabelsRotation=-25}},YAxes=new[]{new Axis{MinLimit=0}}});
            }
            string[] labels=periode.Select(x=>x.ToString("MM/yy")).ToArray();
            double[] Serie(Dictionary<string,double> valeurs)=>periode.Select(x=>valeurs.GetValueOrDefault(x.ToString("yyyy-MM"))).ToArray();
            Graphique("Réservations par mois",labels,Serie(reservations));Graphique("Revenus par mois",labels,Serie(revenus));
            string[] etats=["Disponible","Occupee","Maintenance","HorsService"];
            Graphique("Chambres par statut",["Disponible","Occupée","Maintenance","Hors service"],etats.Select(x=>statuts.GetValueOrDefault(x)).ToArray());
        }
    }
}

