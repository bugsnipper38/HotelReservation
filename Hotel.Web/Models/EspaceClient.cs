using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Hotel.Core.Services;

namespace Hotel.Web.Models;

public class Coordonnees
{
    [Required(ErrorMessage="Saisissez votre nom."),StringLength(80,ErrorMessage="Maximum {1} caractères.")] public string Nom {get;set;}="";
    [Display(Name="Prénom"),Required(ErrorMessage="Saisissez votre prénom."),StringLength(80,ErrorMessage="Maximum {1} caractères.")] public string Prenom {get;set;}="";
    [Display(Name="Téléphone"),Required(ErrorMessage="Saisissez votre téléphone."),StringLength(20,ErrorMessage="Maximum {1} caractères.")] public string Telephone {get;set;}="";
}
public sealed class Inscription:Coordonnees
{
    [Required(ErrorMessage="Saisissez votre email."),EmailAddress(ErrorMessage="Adresse email invalide."),StringLength(150,ErrorMessage="Maximum {1} caractères.")] public string Email {get;set;}="";
    [Display(Name="Mot de passe"),DataType(DataType.Password),Required(ErrorMessage="Saisissez un mot de passe."),RegularExpression(Profil.Regle,ErrorMessage=Profil.Message)] public string Password {get;set;}="";
    [Display(Name="Confirmation"),DataType(DataType.Password),Compare("Password",ErrorMessage="Les mots de passe sont différents.")] public string Confirmation {get;set;}="";
}
public sealed class Profil:Coordonnees
{
    public const string Regle=@"^(?=.*[A-Za-zÀ-ÖØ-öø-ÿ])(?=.*\d).{8,}$", Message="Utilisez au moins 8 caractères, une lettre et un chiffre.";
    [Display(Name="Mot de passe actuel"),DataType(DataType.Password)] public string? Actuel {get;set;}
    [Display(Name="Nouveau mot de passe"),DataType(DataType.Password),RegularExpression(Regle,ErrorMessage=Message)] public string? Nouveau {get;set;}
    [Display(Name="Confirmation du nouveau mot de passe"),DataType(DataType.Password),Compare("Nouveau",ErrorMessage="Les mots de passe sont différents.")] public string? Confirmation {get;set;}
}
public sealed class Connexion
{
    [Required(ErrorMessage="Saisissez votre email."),EmailAddress(ErrorMessage="Adresse email invalide.")] public string Email {get;set;}="";
    [Display(Name="Mot de passe"),Required(ErrorMessage="Saisissez votre mot de passe."),DataType(DataType.Password)] public string Password {get;set;}="";
    [Display(Name="Se souvenir de moi")] public bool Persistant {get;set;}
}
public class Recherche:IValidatableObject
{
    [Display(Name="Arrivée"),DataType(DataType.Date)]public DateOnly Arrivee {get;set;}=DateOnly.FromDateTime(DateTime.Today);
    [Display(Name="Départ"),DataType(DataType.Date)]public DateOnly Depart {get;set;}=DateOnly.FromDateTime(DateTime.Today.AddDays(1));
    [Range(1,999,ErrorMessage="Prévoyez au moins un adulte.")]public int Adultes {get;set;}=1;
    [Range(0,999,ErrorMessage="Le nombre d’enfants doit être positif ou nul.")]public int Enfants {get;set;}
    public IEnumerable<ValidationResult> Validate(ValidationContext context){
        if(Depart<=Arrivee || Arrivee<DateOnly.FromDateTime(DateTime.Today))yield return new("Vérifiez les dates : le départ doit suivre l’arrivée et le séjour doit être à venir.");
    }
    public List<Offre> Offres {get;}=[];
}
public sealed class Offre
{
    public int Id {get;set;} public string Libelle {get;set;}=""; public string? Description {get;set;} public string? Equipements {get;set;}
    public int Capacite {get;set;} public decimal Prix {get;set;} public string? Image {get;set;}
    public decimal Total {get;set;} public int ChambreId {get;set;}
}
public sealed class Choix:Recherche {public int ChambreId {get;set;} public string Numero {get;set;}="";public decimal Montant {get;set;}}
public sealed class Fiche
{
    public int Id {get;set;} public string Code {get;set;}=""; public string Client {get;set;}=""; public string Email {get;set;}="";
    public string Chambre {get;set;}="";public string Statut {get;set;}="";public DateOnly Arrivee {get;set;}public DateOnly Depart {get;set;}
    public decimal Montant {get;set;}public decimal Paye {get;set;}
    public bool Annulable()=>(Statut is "EnAttente" or "Confirmee")&&Arrivee.ToDateTime(TimeOnly.MinValue)>DateTime.Now.AddHours(48);
    public BonReservation Bon(string devise)=>new(Code,Client,Email,Chambre,Arrivee,Depart,Montant,devise,Paye);
}
public sealed record PageSejours(List<Fiche> Lignes,int Page,int Pages,string? Code,string? Statut,string Tri);
public sealed class HotelDbContext(DbContextOptions<HotelDbContext> options):DbContext(options)
{
    public IQueryable<Fiche> Sejours(int client)=>Database.SqlQuery<Fiche>($"""
        SELECT v.id,v.code_reservation Code,v.client,v.client_email Email,v.chambre,v.statut,v.date_arrivee Arrivee,
        v.date_depart Depart,v.montant_total Montant,v.total_paye Paye FROM v_reservations_detail v JOIN reservations r ON r.id=v.id WHERE r.client_id={client}
        """);
}
