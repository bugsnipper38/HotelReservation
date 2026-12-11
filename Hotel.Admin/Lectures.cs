using Microsoft.EntityFrameworkCore;
namespace Hotel.Admin;
internal sealed class ReservationVue
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Client { get; set; } = "";
    public string Chambre { get; set; } = "";
    public string Type { get; set; } = "";
    public DateOnly Arrivee { get; set; }
    public DateOnly Depart { get; set; }
    public string Statut { get; set; } = "";
    public decimal Montant { get; set; }
    public decimal TotalPaye { get; set; }
    public int ClientId { get; set; }
    public int ChambreId { get; set; }
    public int Adultes { get; set; }
    public int Enfants { get; set; }
}
internal sealed class PaiementVue
{
    public int Id { get; set; }
    public int ReservationId { get; set; }
    public string Code { get; set; } = "";
    public string Client { get; set; } = "";
    public string? Reference { get; set; }
    public string Mode { get; set; } = "";
    public string Statut { get; set; } = "";
    public decimal Montant { get; set; }
    public DateTime Date { get; set; }
}
internal sealed class AlerteVue
{
    public int Id { get; set; }
    public string Type { get; set; } = "";
    public string Message { get; set; } = "";
    public bool Lue { get; set; }
    public DateTime Date { get; set; }
}
internal static class Lectures
{
    public static IQueryable<ReservationVue> Reservations(HotelDbContext db)=>db.Database.SqlQueryRaw<ReservationVue>("""
        SELECT v.id,v.code_reservation Code,v.client,v.chambre,v.type_chambre Type,v.date_arrivee Arrivee,v.date_depart Depart,
        v.statut,v.montant_total Montant,v.total_paye TotalPaye,r.client_id ClientId,r.chambre_id ChambreId,r.nb_adultes Adultes,r.nb_enfants Enfants
        FROM v_reservations_detail v JOIN reservations r ON r.id=v.id
        """);
    public static IQueryable<PaiementVue> Paiements(HotelDbContext db)=>db.Database.SqlQueryRaw<PaiementVue>("""
        SELECT p.id,p.reservation_id ReservationId,r.code_reservation Code,CONCAT(c.prenom,' ',c.nom) Client,p.reference,
        p.mode_paiement Mode,p.statut,p.montant,p.date_paiement Date FROM paiements p JOIN reservations r ON r.id=p.reservation_id
        JOIN clients c ON c.id=r.client_id
        """);
    public static IQueryable<AlerteVue> Alertes(HotelDbContext db)=>db.Database.SqlQueryRaw<AlerteVue>(
        "SELECT id,type_alerte Type,message,lue,date_creation Date FROM alertes");
}
