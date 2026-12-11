using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hotel.Core.Services;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel;
using Expression = System.Linq.Expressions.Expression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Hotel.Admin;

internal sealed class ListeViewModel<T>(IDbContextFactory<HotelDbContext> factory) : ObservableObject where T:class,new()
{
    public Func<HotelDbContext,IQueryable<T>>? Source;
    public string[]? ColonnesRecherche;
    public string Recherche="", Tri="Id", Filtre="";
    public int Page=1, TypeId, Pages=1;
    public bool Desc;
    private int version;
    public List<T> Lignes {get; private set;}=[];
    public string Pagination=>$"Page {Page} sur {Pages}";
    public async Task ChargerAsync()
    {
        int ticket=++version;
        await using var db=await factory.CreateDbContextAsync();
        var q=Requete(db);
        int pages=Math.Max(1,(await q.CountAsync()+9)/10);
        int page=Math.Clamp(Page,1,pages);
        var lignes=await q.Skip((page-1)*10).Take(10).ToListAsync();
        if(ticket!=version)return;
        Page=page;Pages=pages;Lignes=lignes;
        OnPropertyChanged(nameof(Lignes));OnPropertyChanged(nameof(Pagination));
    }
    internal IQueryable<T> Requete(HotelDbContext db)
    {
        IQueryable<T> q=Source?.Invoke(db) ?? db.Set<T>().AsNoTracking();
        var p=Expression.Parameter(typeof(T),"ligne");
        Expression? condition=null;
        foreach(var champ in (ColonnesRecherche ?? Champs.Liste(typeof(T))).Where(s=>typeof(T).GetProperty(s)!.PropertyType==typeof(string)))
        {
            var prop=Expression.Property(p,champ);
            var match=Expression.Call(prop,nameof(string.Contains),null,Expression.Constant(Recherche.Trim()));
            condition=condition==null?match:Expression.OrElse(condition,match);
        }
        if(Recherche.Trim().Length>0 && condition!=null) q=q.Where(Expression.Lambda<Func<T,bool>>(condition,p));
        if(typeof(T)==typeof(Chambre))
        {
            if(TypeId>0) q=q.Where(x=>EF.Property<int>(x,"TypeChambreId")==TypeId);
            if(Filtre.Length>0) q=q.Where(x=>EF.Property<string>(x,"Statut")==Filtre);
        }
        else if(typeof(T)==typeof(Utilisateur) && Filtre.Length>0) q=q.Where(x=>EF.Property<string>(x,"Role")==Filtre);
        else if(typeof(T)==typeof(Client) && Filtre.Length>0) q=q.Where(x=>EF.Property<string>(x,"Pays")==Filtre);
        else if(typeof(T)==typeof(TypeChambre) && int.TryParse(Filtre,out var capacite)) q=q.Where(x=>EF.Property<int>(x,"Capacite")==capacite);
        var ordre=Desc?q.OrderByDescending(x=>EF.Property<object>(x,Tri)):q.OrderBy(x=>EF.Property<object>(x,Tri));
        return ordre.ThenBy(x=>EF.Property<int>(x,"Id"));
    }
}

internal sealed partial class ListeView<T> : UserControl where T:class,new()
{
    private readonly ListeViewModel<T> vm;
    private readonly DataGrid grid=new(){AutoGenerateColumns=false,IsReadOnly=true,SelectionMode=DataGridSelectionMode.Single};
    public ListeView(IDbContextFactory<HotelDbContext> factory,Identite user,IPasswordService passwords,string titre)
    {
        vm=new(factory); DataContext=vm;
        var root=new DockPanel();
        var haut=new StackPanel(); DockPanel.SetDock(haut,Dock.Top);root.Children.Add(haut);
        haut.Children.Add(new TextBlock{Text=titre,FontSize=24,Margin=new Thickness(4,0,0,12)});
        var outils=new WrapPanel();haut.Children.Add(outils);
        var recherche=new TextBox{Width=150,Margin=new Thickness(4)};
        outils.Children.Add(new TextBlock{Text="Recherche",VerticalAlignment=VerticalAlignment.Center}); outils.Children.Add(recherche);
        var filtre=new ComboBox{MinWidth=90,Margin=new Thickness(4)};
        outils.Children.Add(new TextBlock{Text=typeof(T)==typeof(Client)?"Pays":typeof(T)==typeof(TypeChambre)?"Capacité":typeof(T)==typeof(Chambre)?"Statut":"Rôle",VerticalAlignment=VerticalAlignment.Center});
        outils.Children.Add(filtre);
        var types=new ComboBox{MinWidth=100,Margin=new Thickness(4)};
        if(typeof(T)==typeof(Chambre))outils.Children.Add(types);
        
        var actions=Actions;haut.Children.Add(actions);
        
        Bouton(outils,"Rechercher",async()=>{vm.Page=1;vm.Recherche=recherche.Text;vm.Filtre=filtre.SelectedIndex>0?filtre.Text:"";vm.TypeId=types.SelectedValue is int id?id:0;await vm.ChargerAsync();});
        async Task Editer(bool ajout)
        {
            if(!ajout && grid.SelectedItem is not T){MessageBox.Show("Sélectionnez une ligne.");return;}
            if(typeof(T)==typeof(Utilisateur)&&user.Role!="Admin")return;
            await using var db=await factory.CreateDbContextAsync();
            var ligne=ajout?new T():await db.Set<T>().FindAsync(typeof(T).GetProperty("Id")!.GetValue(grid.SelectedItem));
            if(ligne==null){await vm.ChargerAsync();return;}
            var form=new Editeur<T>(factory,db,ligne,ajout,passwords){Owner=Window.GetWindow(this)};
            await form.InitialiserAsync();
            if(form.ShowDialog()==true)await RechargerAsync();
        }
        Bouton(actions,"Ajouter",()=>Editer(true));Bouton(actions,"Modifier",()=>Editer(false));
        Bouton(actions,"Supprimer",async()=>{
            if(grid.SelectedItem is not T ligne){MessageBox.Show("Sélectionnez une ligne.");return;}
            if(ligne is Utilisateur u && (user.Role!="Admin"||u.Id==user.Id)){MessageBox.Show("Vous ne pouvez pas supprimer ce compte.");return;}
            if(MessageBox.Show("Supprimer la ligne sélectionnée ?",titre,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            await using var db=await factory.CreateDbContextAsync(); db.Remove(ligne);
            try{await db.SaveChangesAsync();}catch(DbUpdateException ex) when(ex.GetBaseException() is MySqlConnector.MySqlException { Number:1451 }){
                Serilog.Log.Warning(ex,"Suppression refusée par une contrainte de référence");
                MessageBox.Show("Suppression impossible : cet élément est utilisé par un autre enregistrement.");return;}
            await RechargerAsync();
        });
        ConstruireGrille(root,Champs.Liste(typeof(T)));
        async Task RechargerAsync()
        {
            await using var db=await factory.CreateDbContextAsync();
            string[] choix=typeof(T)==typeof(Utilisateur)?Champs.Roles:typeof(T)==typeof(Chambre)?Champs.Statuts:
                typeof(T)==typeof(Client)?await db.ClientRows.Where(x=>x.Pays!=null).Select(x=>x.Pays!).Distinct().OrderBy(x=>x).ToArrayAsync():
                (await db.TypeChambreRows.Select(x=>x.Capacite).Distinct().OrderBy(x=>x).ToArrayAsync()).Select(x=>x.ToString()).ToArray();
            filtre.ItemsSource=new[]{"Tous"}.Concat(choix);filtre.SelectedIndex=Math.Max(0,Array.IndexOf(choix,vm.Filtre)+1);
            if(filtre.SelectedIndex==0)vm.Filtre="";
            if(typeof(T)==typeof(Chambre)){
                var choixTypes=await db.TypeChambreRows.OrderBy(x=>x.Libelle).ToListAsync();choixTypes.Insert(0,new TypeChambre{Libelle="Tous les types"});
                types.DisplayMemberPath="Libelle";types.SelectedValuePath="Id";types.ItemsSource=choixTypes;types.SelectedValue=vm.TypeId;
                var col=grid.Columns.OfType<DataGridTextColumn>().Single(c=>c.SortMemberPath=="TypeChambreId");
                col.Binding=new Binding("TypeChambreId"){Converter=new NomType(choixTypes.ToDictionary(x=>x.Id,x=>x.Libelle))};
            }
            await vm.ChargerAsync();
        }
        if(typeof(T)==typeof(Client)||typeof(T)==typeof(Chambre))ActiverTransferts(factory,titre,RechargerAsync);
        Loaded+=async(_,_)=>await RechargerAsync();
    }
    private static void Bouton(Panel panel,string nom,Func<Task> action)=>panel.Children.Add(new Button{Content=nom,Command=new AsyncRelayCommand(action)});
    private void ConstruireGrille(DockPanel root,string[] colonnes)
    {
        var bas=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(bas,Dock.Bottom);root.Children.Add(bas);
        Bouton(bas,"Précédent",async()=>{if(vm.Page>1){vm.Page--;await vm.ChargerAsync();}});
        var page=new TextBlock{VerticalAlignment=VerticalAlignment.Center};page.SetBinding(TextBlock.TextProperty,"Pagination");bas.Children.Add(page);
        Bouton(bas,"Suivant",async()=>{if(vm.Page<vm.Pages){vm.Page++;await vm.ChargerAsync();}});
        foreach(var n in colonnes)grid.Columns.Add(new DataGridTextColumn{Header=Champs.Titre(n),Binding=new Binding(n),SortMemberPath=n});
        grid.Sorting+=async(_,e)=>{e.Handled=true;vm.Desc=vm.Tri==e.Column.SortMemberPath&&!vm.Desc;vm.Tri=e.Column.SortMemberPath;vm.Page=1;
            foreach(var col in grid.Columns)col.SortDirection=null;
            e.Column.SortDirection=vm.Desc?ListSortDirection.Descending:ListSortDirection.Ascending;await vm.ChargerAsync();};
        grid.SetBinding(DataGrid.ItemsSourceProperty,"Lignes");root.Children.Add(grid);Content=root;
    }
    private sealed class NomType(Dictionary<int,string> noms):IValueConverter
    {
        public object Convert(object value,Type target,object parameter,System.Globalization.CultureInfo culture)=>value is int id && noms.TryGetValue(id,out var nom)?nom:"";
        public object ConvertBack(object value,Type target,object parameter,System.Globalization.CultureInfo culture)=>throw new NotSupportedException();
    }
}


