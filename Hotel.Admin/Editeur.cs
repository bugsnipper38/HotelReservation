using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Net.Mail;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.Input;
using Hotel.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace Hotel.Admin;

internal sealed class Editeur<T> : Window where T:class,new()
{
    private readonly HotelDbContext db;
    private readonly IDbContextFactory<HotelDbContext> factory;
    private readonly T ligne;
    private readonly bool ajout;
    private readonly IPasswordService passwords;
    private readonly StackPanel panel=new(){Margin=new Thickness(20)};
    private readonly Dictionary<PropertyInfo,Control> champs=[];
    private readonly PasswordBox password=new();
    private readonly List<(ImageChambre Image,string? Source)> images=[];
    private readonly List<Tarif> tarifs=[];
    private readonly List<ImageChambre> anciennesImages=[];
    private readonly List<Tarif> anciensTarifs=[];
    private readonly TextBlock erreur=new(){Foreground=System.Windows.Media.Brushes.DarkRed,TextWrapping=TextWrapping.Wrap};
    private bool enregistrement;
    public Editeur(IDbContextFactory<HotelDbContext> factory,HotelDbContext db,T ligne,bool ajout,IPasswordService passwords)
    {
        this.factory=factory;this.db=db;this.ligne=ligne;this.ajout=ajout;this.passwords=passwords;
        Title=ajout?"Ajouter":"Modifier";Width=510;Height=650;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        Closing+=(_,e)=>e.Cancel=enregistrement;
    }
    private void Etiquette(string texte)=>panel.Children.Add(new TextBlock{Text=texte,Margin=new Thickness(0,8,0,2)});
    private void Bouton(string label,Action action){var b=new Button{Content=label};b.Click+=(_,_)=>action();panel.Children.Add(b);}
    public async Task InitialiserAsync()
    {
        foreach(var p in typeof(T).GetProperties().Where(p=>p.Name!="Id" && p.Name!="MotDePasseHash"))
        {
            Etiquette(Champs.Titre(p.Name));
            object? valeur=p.GetValue(ligne);
            Control c;
            if(p.Name=="TypeChambreId")
            {
                var types=await db.TypeChambreRows.AsNoTracking().OrderBy(x=>x.Libelle).ToListAsync();
                c=new ComboBox{ItemsSource=types,DisplayMemberPath="Libelle",SelectedValuePath="Id",SelectedValue=valeur};
            }
            else if(p.Name is "Role" or "Statut"){
                var choix=p.Name=="Role"?Champs.Roles:Champs.Statuts;
                c=new ComboBox{ItemsSource=choix,SelectedItem=ajout?(p.Name=="Role"?"Receptionniste":"Disponible"):valeur};
            }
            else if(p.PropertyType==typeof(bool))c=new CheckBox{IsChecked=ajout || (bool)valeur!};
            else c=new TextBox{Text=valeur?.ToString()??"",MaxLength=p.GetCustomAttribute<MaxLengthAttribute>()?.Length??0};
            champs[p]=c;panel.Children.Add(c);
        }
        if(ligne is Utilisateur){Etiquette(ajout?"Mot de passe":"Nouveau mot de passe (facultatif)");panel.Children.Add(password);}
        if(ligne is TypeChambre type)await DetailsAsync(type);
        panel.Children.Add(erreur);
        panel.Children.Add(new Button{Content="Enregistrer",Command=new AsyncRelayCommand(EnregistrerAsync)});
        Bouton("Annuler",()=>DialogResult=false);
    }

    private async Task DetailsAsync(TypeChambre type)
    {
        anciennesImages.AddRange(await db.ImageChambreRows.Where(x=>x.TypeChambreId==type.Id).ToListAsync());
        images.AddRange(anciennesImages.Select(x=>(x,(string?)null)));
        anciensTarifs.AddRange(await db.TarifRows.Where(x=>x.TypeChambreId==type.Id).OrderBy(x=>x.DateDebut).ToListAsync());
        tarifs.AddRange(anciensTarifs);
        Etiquette("Images");var liste=new ListBox();panel.Children.Add(liste);
        void Rafraichir()=>liste.ItemsSource=images.Select(x=>(x.Image.EstPrincipale?"★ ":"")+Path.GetFileName(x.Source??x.Image.CheminImage)).ToList();
        Rafraichir();
        Bouton("Ajouter une image",()=>{
            var fichier=new OpenFileDialog{Filter="Images|*.jpg;*.jpeg;*.png;*.webp"};
            if(fichier.ShowDialog(this)!=true)return;
            var chemin=Path.Combine("Images",Guid.NewGuid().ToString("N")+Path.GetExtension(fichier.FileName));
            images.Add((new ImageChambre{CheminImage=chemin,EstPrincipale=images.Count==0},fichier.FileName));Rafraichir();
        });
        Bouton("Choisir comme image principale",()=>{int i=liste.SelectedIndex;if(i<0)return;foreach(var x in images)x.Image.EstPrincipale=false;images[i].Image.EstPrincipale=true;Rafraichir();});
        Bouton("Retirer l’image",()=>{if(liste.SelectedIndex<0)return;images.RemoveAt(liste.SelectedIndex);if(images.Count>0 && !images.Any(x=>x.Image.EstPrincipale))images[0].Image.EstPrincipale=true;Rafraichir();});
        Etiquette("Tarifs saisonniers");var saisons=new ListBox();panel.Children.Add(saisons);
        var libelle=new TextBox{MaxLength=80};var debut=new DatePicker();var fin=new DatePicker();var prix=new TextBox();
        Etiquette("Libellé du tarif");panel.Children.Add(libelle);Etiquette("Début");panel.Children.Add(debut);
        Etiquette("Fin");panel.Children.Add(fin);Etiquette("Prix par nuit");panel.Children.Add(prix);
        void Afficher()=>saisons.ItemsSource=tarifs.Select(t=>$"{t.Libelle} · {t.DateDebut:d} – {t.DateFin:d} · {t.PrixNuit:N2}").ToList();
        saisons.SelectionChanged+=(_,_)=>{if(saisons.SelectedIndex<0)return;var t=tarifs[saisons.SelectedIndex];libelle.Text=t.Libelle;prix.Text=t.PrixNuit.ToString();debut.SelectedDate=t.DateDebut.ToDateTime(TimeOnly.MinValue);fin.SelectedDate=t.DateFin.ToDateTime(TimeOnly.MinValue);};
        void Tarif(bool modifier){
            int index=saisons.SelectedIndex;if(modifier&&index<0){erreur.Text="Sélectionnez un tarif.";return;}
            if(string.IsNullOrWhiteSpace(libelle.Text)||debut.SelectedDate is not DateTime d||fin.SelectedDate is not DateTime f||f<d||!PrixValide(prix.Text,out var montant)){
                erreur.Text="Vérifiez le libellé, les dates et le prix positif du tarif.";return;}
            var t=modifier?tarifs[index]:new Tarif();t.Libelle=libelle.Text.Trim();t.DateDebut=DateOnly.FromDateTime(d);t.DateFin=DateOnly.FromDateTime(f);t.PrixNuit=montant;
            if(!modifier)tarifs.Add(t);erreur.Text="";Afficher();
        }
        Afficher();Bouton("Ajouter le tarif",()=>Tarif(false));Bouton("Modifier le tarif sélectionné",()=>Tarif(true));
        Bouton("Retirer le tarif",()=>{if(saisons.SelectedIndex>=0){tarifs.RemoveAt(saisons.SelectedIndex);Afficher();}});
    }
    private static bool PrixValide(string texte,out decimal prix)=>decimal.TryParse(texte,out prix)&&prix>0&&prix<=99999999.99m&&decimal.Round(prix,2)==prix;
    private async Task EnregistrerAsync()
    {
        erreur.Text=""; var copies=new List<string>();
        try{
            foreach(var (p,c) in champs){
                if(c is CheckBox check){p.SetValue(ligne,check.IsChecked==true);continue;}
                if(c is ComboBox combo){p.SetValue(ligne,combo.SelectedValue??throw new ArgumentException("Choisissez : "+Champs.Titre(p.Name)));continue;}
                var valeur=((TextBox)c).Text.Trim();
                if(p.PropertyType==typeof(int)){
                    if(!int.TryParse(valeur,out var n)||(p.Name=="Capacite"&&n<1))throw new ArgumentException("Valeur incorrecte : "+Champs.Titre(p.Name));
                    p.SetValue(ligne,n);
                }else if(p.PropertyType==typeof(decimal)){
                    if(!PrixValide(valeur,out var n))throw new ArgumentException("Saisissez un prix positif avec deux décimales au maximum.");p.SetValue(ligne,n);
                }else{
                    if(valeur.Length==0 && new NullabilityInfoContext().Create(p).WriteState==NullabilityState.NotNull)throw new ArgumentException("Champ obligatoire : "+Champs.Titre(p.Name));
                    if(p.Name=="Email" && (!MailAddress.TryCreate(valeur,out var mail)||mail.Address!=valeur))throw new ArgumentException("Adresse email invalide.");
                    p.SetValue(ligne,valeur.Length==0?null:valeur);
                }
            }
            if(ligne is Utilisateur u && (ajout||password.Password.Length>0)){var secret=password.Password;u.MotDePasseHash=await Task.Run(()=>passwords.Hash(secret));}
            enregistrement=true;panel.IsEnabled=false;
            // Un contexte d’écriture neuf permet de réessayer après une erreur de contrainte.
            
            await using var write=await factory.CreateDbContextAsync();
            await using var tx=await write.Database.BeginTransactionAsync();
            if(ajout){typeof(T).GetProperty("Id")!.SetValue(ligne,0);write.Add(ligne);}else write.Update(ligne);
            await write.SaveChangesAsync();
            if(ligne is TypeChambre type){
                foreach(var x in anciennesImages.Where(x=>!images.Any(i=>i.Image==x)))write.Remove(x);
                foreach(var t in anciensTarifs.Except(tarifs))write.Remove(t);
                foreach(var (img,source) in images){
                    img.TypeChambreId=type.Id;
                    if(source!=null){
                        string destination=Path.Combine(((App)Application.Current).DossierImages,Path.GetFileName(img.CheminImage));
                        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                        await using var entree=File.OpenRead(source);
                        await using var sortie=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true);
                        copies.Add(destination);await entree.CopyToAsync(sortie);
                        img.Id=0;write.Add(img);
                    }else write.Update(img);
                }
                foreach(var tarif in tarifs){tarif.TypeChambreId=type.Id;if(anciensTarifs.Contains(tarif))write.Update(tarif);else{tarif.Id=0;write.Add(tarif);}}
                await write.SaveChangesAsync();
            }
            await tx.CommitAsync();copies.Clear();enregistrement=false;DialogResult=true;
        }catch(Exception ex){
            Serilog.Log.Warning(ex,"Enregistrement refusé");
            erreur.Text=ex.GetBaseException() is MySqlConnector.MySqlException {Number:1062}?"Cette valeur existe déjà (email, numéro ou libellé).":ex.GetBaseException().Message;
        }finally{enregistrement=false;panel.IsEnabled=true;foreach(var copie in copies)File.Delete(copie);}
    }
}

