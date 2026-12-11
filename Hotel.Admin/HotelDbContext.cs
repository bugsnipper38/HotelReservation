using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
namespace Hotel.Admin;

public sealed class HotelDbContext(DbContextOptions<HotelDbContext> options) : DbContext(options)
{
    public DbSet<Utilisateur> UtilisateurRows => Set<Utilisateur>();
    public DbSet<Client> ClientRows => Set<Client>();
    public DbSet<TypeChambre> TypeChambreRows => Set<TypeChambre>();
    public DbSet<Chambre> ChambreRows => Set<Chambre>();
    public DbSet<Tarif> TarifRows => Set<Tarif>();
    public DbSet<ImageChambre> ImageChambreRows => Set<ImageChambre>();
}

[Table("utilisateurs")]
public sealed class Utilisateur
{
    [Column("id")] public int Id { get; set; }
    [Column("nom"), MaxLength(80)] public string Nom { get; set; } = "";
    [Column("prenom"), MaxLength(80)] public string Prenom { get; set; } = "";
    [Column("email"), MaxLength(150)] public string Email { get; set; } = "";
    [Column("telephone"), MaxLength(20)] public string? Telephone { get; set; }
    [Column("mot_de_passe_hash"), MaxLength(255)] public string MotDePasseHash { get; set; } = "";
    [Column("role")] public string Role { get; set; } = "";
    [Column("actif")] public bool Actif { get; set; }
}

[Table("clients")]
public sealed class Client
{
    [Column("id")] public int Id { get; set; }
    [Column("nom"), MaxLength(80)] public string Nom { get; set; } = "";
    [Column("prenom"), MaxLength(80)] public string Prenom { get; set; } = "";
    [Column("email"), MaxLength(150)] public string Email { get; set; } = "";
    [Column("telephone"), MaxLength(20)] public string? Telephone { get; set; }
    [Column("cin_passeport"), MaxLength(30)] public string? CinPasseport { get; set; }
    [Column("adresse"), MaxLength(255)] public string? Adresse { get; set; }
    [Column("ville"), MaxLength(80)] public string? Ville { get; set; }
    [Column("pays"), MaxLength(80)] public string? Pays { get; set; }
}

[Table("types_chambre")]
public sealed class TypeChambre
{
    [Column("id")] public int Id { get; set; }
    [Column("libelle"), MaxLength(80)] public string Libelle { get; set; } = "";
    [Column("description")] public string? Description { get; set; }
    [Column("capacite")] public int Capacite { get; set; }
    [Column("prix_base")] public decimal PrixBase { get; set; }
    [Column("equipements"), MaxLength(255)] public string? Equipements { get; set; }
}

[Table("chambres")]
public sealed class Chambre
{
    [Column("id")] public int Id { get; set; }
    [Column("numero"), MaxLength(10)] public string Numero { get; set; } = "";
    [Column("etage")] public int Etage { get; set; }
    [Column("type_chambre_id")] public int TypeChambreId { get; set; }
    [Column("statut")] public string Statut { get; set; } = "";
    [Column("notes"), MaxLength(255)] public string? Notes { get; set; }
}

[Table("tarifs")]
public sealed class Tarif
{
    [Column("id")] public int Id { get; set; }
    [Column("type_chambre_id")] public int TypeChambreId { get; set; }
    [Column("libelle"), MaxLength(80)] public string Libelle { get; set; } = "";
    [Column("date_debut")] public DateOnly DateDebut { get; set; }
    [Column("date_fin")] public DateOnly DateFin { get; set; }
    [Column("prix_nuit")] public decimal PrixNuit { get; set; }
}

[Table("images_type_chambre")]
public sealed class ImageChambre
{
    [Column("id")] public int Id { get; set; }
    [Column("type_chambre_id")] public int TypeChambreId { get; set; }
    [Column("chemin_image"), MaxLength(255)] public string CheminImage { get; set; } = "";
    [Column("est_principale")] public bool EstPrincipale { get; set; }
}
