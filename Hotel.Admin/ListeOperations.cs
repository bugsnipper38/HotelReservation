using Microsoft.EntityFrameworkCore;
using System.Windows;
using System.Windows.Controls;

namespace Hotel.Admin;

internal sealed partial class ListeView<T>
{
    internal readonly WrapPanel Filtres=new(), Actions=new();
    internal Func<Task>? ActualiserEntete;
    internal T Selection()=>grid.SelectedItem as T ?? throw new ArgumentException("Sélectionnez une ligne.");
    internal void Action(string titre,Func<Task> agir)=>Bouton(Actions,titre,async()=>{
        try{await agir();await ActualiserAsync();}catch(Exception ex){App.Signaler(ex);}
    });
    internal Task ActualiserAsync()=>RechargerOperationsAsync();
    private async Task RechargerOperationsAsync(){
        if(ActualiserEntete!=null)await ActualiserEntete();
        await vm.ChargerAsync();
    }
    internal void Source(Func<HotelDbContext,IQueryable<T>> source)=>vm.Source=source;
    internal ListeView(IDbContextFactory<HotelDbContext> factory,string titre,string[] colonnes,string[] recherche)
    {
        vm=new(factory){ColonnesRecherche=recherche};DataContext=vm;
        var root=new DockPanel();var haut=new StackPanel();DockPanel.SetDock(haut,Dock.Top);root.Children.Add(haut);
        haut.Children.Add(new TextBlock{Text=titre,FontSize=24,Margin=new Thickness(4,0,0,12)});
        haut.Children.Add(Filtres);haut.Children.Add(Actions);
        var texte=new TextBox{Width=140,Margin=new Thickness(4),ToolTip="Recherche"};
        Filtres.Children.Add(new TextBlock{Text="Recherche",VerticalAlignment=VerticalAlignment.Center});Filtres.Children.Add(texte);
        Bouton(Filtres,"Rechercher",async()=>{vm.Recherche=texte.Text;vm.Page=1;await ActualiserAsync();});
        ConstruireGrille(root,colonnes);Loaded+=async(_,_)=>await ActualiserAsync();
    }
}
