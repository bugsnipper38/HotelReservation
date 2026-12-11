using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace Hotel.Core.Services;

public sealed class ChambreDisponible
{
    public int Id { get; set; }
    public string Numero { get; set; } = "";
    public int TypeChambreId { get; set; }
    public decimal PrixBase { get; set; }
}
public sealed class TarifLecture
{
    public DateOnly Debut { get; set; }
    public DateOnly Fin { get; set; }
    public decimal Prix { get; set; }
}
public record ReservationCreee(int Id, string Code, decimal Montant);
public interface IReservationService
{
    Task<List<ChambreDisponible>> GetChambresDisponiblesAsync(DateOnly dateArrivee, DateOnly dateDepart,int exclure=0);
    Task<decimal> CalculerMontant(int typeChambreId, DateOnly dateArrivee, DateOnly dateDepart);
    Task<ReservationCreee> CreerReservationAsync(int clientId, int chambreId, DateOnly dateArrivee, DateOnly dateDepart,
        int adultes = 1, int enfants = 0, int? utilisateurId = null);
}

public sealed class ReservationService(IDbContextFactory<HotelServiceContext> factory) : IReservationService
{
    private static void Valider(DateOnly debut, DateOnly fin)
    {
        if (fin <= debut) throw new ArgumentException("Le départ doit suivre l’arrivée.");
    }

    public async Task<List<ChambreDisponible>> GetChambresDisponiblesAsync(DateOnly dateArrivee, DateOnly dateDepart,int exclure=0)
    {
        Valider(dateArrivee,dateDepart);
        await using var db = await factory.CreateDbContextAsync();
        return await db.Database.SqlQuery<ChambreDisponible>($"""
            SELECT c.id, c.numero, t.id AS TypeChambreId, t.prix_base AS PrixBase
            FROM chambres c JOIN types_chambre t ON t.id=c.type_chambre_id
            WHERE (c.statut='Disponible' OR (c.statut='Occupee' AND EXISTS(SELECT 1 FROM reservations propre WHERE propre.id={exclure} AND propre.chambre_id=c.id AND propre.statut='EnCours'))) AND NOT EXISTS (
                SELECT 1 FROM reservations r WHERE r.chambre_id=c.id AND r.id<>{exclure} AND r.statut NOT IN ('Annulee','Terminee')
                AND r.date_arrivee < {dateDepart} AND r.date_depart > {dateArrivee})
            ORDER BY c.numero
            """).ToListAsync();
    }

    public async Task<decimal> CalculerMontant(int typeChambreId, DateOnly dateArrivee, DateOnly dateDepart)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await PrixAsync(db,typeChambreId,dateArrivee,dateDepart);
    }

    internal static async Task<decimal> PrixAsync(HotelServiceContext db,int type,DateOnly debut,DateOnly fin)
    {
        Valider(debut,fin);
        var prixBase = (await db.Database.SqlQuery<decimal>($"SELECT prix_base AS Value FROM types_chambre WHERE id={type}").ToListAsync()).Single();
        var tarifs = await db.Database.SqlQuery<TarifLecture>($"""
            SELECT date_debut AS Debut,date_fin AS Fin,prix_nuit AS Prix FROM tarifs
            WHERE type_chambre_id={type} AND date_fin >= {debut} AND date_debut < {fin}
            ORDER BY date_debut DESC,id DESC
            """).ToListAsync();
        decimal somme = 0;
        // Si deux tarifs couvrent la même nuit, le dernier début de saison prévaut.
        for (var nuit=debut; nuit<fin; nuit=nuit.AddDays(1))
            somme += tarifs.FirstOrDefault(t => t.Debut <= nuit && nuit <= t.Fin)?.Prix ?? prixBase;
        return somme;
    }

    public async Task<ReservationCreee> CreerReservationAsync(int clientId,int chambreId,DateOnly dateArrivee,DateOnly dateDepart,
        int adultes=1,int enfants=0,int? utilisateurId=null)
    {
        Valider(dateArrivee,dateDepart);
        if (adultes<1 || enfants<0) throw new ArgumentException("Nombre de voyageurs incorrect.");
        await using var db=await factory.CreateDbContextAsync();
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        // Sérialise les réservations concurrentes de la même chambre.
        var types=await db.Database.SqlQuery<int>($"SELECT type_chambre_id AS Value FROM chambres WHERE id={chambreId} AND statut='Disponible' FOR UPDATE").ToListAsync();
        if (types.Count==0) throw new InvalidOperationException("Chambre indisponible.");
        var type=types.Single();
        var capacite=(await db.Database.SqlQuery<int>($"SELECT capacite AS Value FROM types_chambre WHERE id={type}").ToListAsync()).Single();
        if ((long)adultes+enfants>capacite) throw new ArgumentException("Capacité de la chambre dépassée.");
        var conflits=await db.Database.SqlQuery<int>($"SELECT id AS Value FROM reservations WHERE chambre_id={chambreId} AND statut NOT IN ('Annulee','Terminee') AND date_arrivee<{dateDepart} AND date_depart>{dateArrivee} LIMIT 1").ToListAsync();
        if (conflits.Count>0) throw new InvalidOperationException("Chambre déjà réservée.");
        var montant=await PrixAsync(db,type,dateArrivee,dateDepart);
        var source=utilisateurId.HasValue ? "BackOffice" : "FrontOffice";
        for (int tentative=0;tentative<32;tentative++)
        {
            var code=$"RES-{DateTime.Today:yyyyMMdd}-{RandomNumberGenerator.GetInt32(10000):D4}";
            try
            {
                await db.Database.ExecuteSqlAsync($"""
                    INSERT INTO reservations(code_reservation,client_id,chambre_id,date_arrivee,date_depart,nb_adultes,nb_enfants,montant_total,source,utilisateur_id)
                    VALUES({code},{clientId},{chambreId},{dateArrivee},{dateDepart},{adultes},{enfants},{montant},{source},{utilisateurId})
                    """);
            }
            catch (MySqlConnector.MySqlException ex) when (ex.Number==1062) { Serilog.Log.Debug("Collision de code de réservation, nouvelle tentative"); continue; }
            var id=(await db.Database.SqlQuery<int>($"SELECT id AS Value FROM reservations WHERE code_reservation={code}").ToListAsync()).Single();
            await db.Database.ExecuteSqlAsync($"INSERT INTO alertes(type_alerte,message,reservation_id) VALUES('NouvelleReservation',{ "Nouvelle réservation · "+code },{id})");
            await tx.CommitAsync();
            Serilog.Log.Information("Réservation {Code} créée par utilisateur {UtilisateurId}",code,utilisateurId);
            return new(id,code,montant);
        }
        throw new InvalidOperationException("Impossible d’attribuer un code unique.");
    }
}
