using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Hotel.Core.Services;

public sealed class Sejour
{
    public int Id {get;set;}
    public int ClientId {get;set;}
    public int ChambreId {get;set;}
    public int Adultes {get;set;}
    public int Enfants {get;set;}
    public string Statut {get;set;}="";
    public decimal Montant {get;set;}
}

public sealed class SejourService(IDbContextFactory<HotelServiceContext> factory)
{
    internal static async Task<Sejour> LireAsync(HotelServiceContext db,int id) =>
        (await db.Database.SqlQuery<Sejour>($"SELECT id,client_id ClientId,chambre_id ChambreId,nb_adultes Adultes,nb_enfants Enfants,statut,montant_total Montant FROM reservations WHERE id={id} FOR UPDATE").ToListAsync()).Single();

    private static async Task SynchroniserChambre(HotelServiceContext db,int id)
    {
        await db.Database.ExecuteSqlAsync($"""
            UPDATE chambres SET statut=IF(EXISTS(SELECT 1 FROM reservations WHERE chambre_id={id} AND statut='EnCours'),'Occupee','Disponible')
            WHERE id={id} AND statut IN ('Occupee','Disponible')
            """);
    }

    public async Task ModifierAsync(int id,int chambre,DateOnly debut,DateOnly fin,int adultes,int enfants,Identite user)
    {
        if(adultes<1 || enfants<0 || fin<=debut)throw new ArgumentException("Vérifiez les dates et le nombre de voyageurs.");
        await using var db=await factory.CreateDbContextAsync();
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var r=await LireAsync(db,id);
        if(r.Statut is "Annulee" or "Terminee")throw new InvalidOperationException("Ce séjour est clôturé.");
        var types=await db.Database.SqlQuery<int>($"SELECT type_chambre_id Value FROM chambres WHERE id={chambre} AND (statut='Disponible' OR (id={r.ChambreId} AND {r.Statut}='EnCours' AND statut='Occupee')) FOR UPDATE").ToListAsync();
        if(types.Count==0)throw new InvalidOperationException("Chambre indisponible.");
        var type=types.Single();
        var capacite=await db.Database.SqlQuery<int>($"SELECT capacite Value FROM types_chambre WHERE id={type}").SingleAsync();
        if((long)adultes+enfants>capacite)throw new ArgumentException("Capacité de la chambre dépassée.");
        if(await db.Database.SqlQuery<int>($"SELECT id Value FROM reservations WHERE chambre_id={chambre} AND id<>{id} AND statut NOT IN ('Annulee','Terminee') AND date_arrivee<{fin} AND date_depart>{debut}").AnyAsync())
            throw new InvalidOperationException("Chambre déjà réservée pour cette période.");
        var montant=await ReservationService.PrixAsync(db,type,debut,fin);
        if(montant<await PayeAsync(db,id))throw new InvalidOperationException("Remboursez le trop-perçu avant de réduire le montant du séjour.");
        await db.Database.ExecuteSqlAsync($"UPDATE reservations SET chambre_id={chambre},date_arrivee={debut}, date_depart={fin},nb_adultes={adultes},nb_enfants={enfants},montant_total={montant} WHERE id={id}");
        if(r.Statut=="EnCours"){await SynchroniserChambre(db,r.ChambreId);await SynchroniserChambre(db,chambre);}
        await tx.CommitAsync();
        Log.Information("Réservation {Id} modifiée par {Utilisateur}",id,user.Email);
    }

    public async Task TransitionAsync(int id,string cible,Identite user)
    {
        await using var db=await factory.CreateDbContextAsync();
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var r=await LireAsync(db,id);
        bool permis=(r.Statut,cible) switch {("EnAttente","Confirmee") or ("Confirmee","EnCours") or ("EnCours","Terminee")=>true,(_,"Annulee")=>r.Statut is not ("Annulee" or "Terminee"),_=>false};
        if(!permis)throw new InvalidOperationException("Transition de statut impossible.");
        var chambre=(await db.Database.SqlQuery<string>($"SELECT statut Value FROM chambres WHERE id={r.ChambreId} FOR UPDATE").ToListAsync()).Single();
        if(cible=="EnCours" && chambre!="Disponible")throw new InvalidOperationException("La chambre est indisponible.");
        await db.Database.ExecuteSqlAsync($"UPDATE reservations SET statut={cible} WHERE id={id}");
        if(cible!="Confirmee")await SynchroniserChambre(db,r.ChambreId);
        await tx.CommitAsync();
        Log.Information("Réservation {Id} : {Avant} vers {Apres} par {Utilisateur}",id,r.Statut,cible,user.Email);
    }

    private static Task<decimal> PayeAsync(HotelServiceContext db,int id)=>
        db.Database.SqlQuery<decimal>($"SELECT COALESCE(SUM(montant),0) Value FROM paiements WHERE reservation_id={id} AND statut='Valide'").SingleAsync();

    public async Task PayerAsync(int id,decimal montant,string mode,string reference,Identite user)
    {
        if(montant<=0 || decimal.Round(montant,2)!=montant || reference.Length>80 || mode is not ("Especes" or "Carte" or "Cheque" or "Virement"))
            throw new ArgumentException("Vérifiez le montant, le mode et la référence.");
        await using var db=await factory.CreateDbContextAsync();
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var r=await LireAsync(db,id);
        if(montant>r.Montant-await PayeAsync(db,id))throw new ArgumentException("Le paiement dépasse le reste à payer.");
        await db.Database.ExecuteSqlAsync($"INSERT INTO paiements(reservation_id,montant,mode_paiement,reference) VALUES({id},{montant},{mode},{reference})");
        await tx.CommitAsync();Log.Information("Paiement {Montant} sur réservation {Id} par {Utilisateur}",montant,id,user.Email);
    }

    public async Task RembourserAsync(int id,int reservation,Identite user)
    {
        await using var db=await factory.CreateDbContextAsync();
        await using var tx=await db.Database.BeginTransactionAsync();
        await LireAsync(db,reservation);
        if(await db.Database.ExecuteSqlAsync($"UPDATE paiements SET statut='Rembourse' WHERE id={id} AND reservation_id={reservation} AND statut='Valide'")!=1)
            throw new InvalidOperationException("Seul un paiement validé peut être remboursé.");
        await tx.CommitAsync();Log.Information("Paiement {Id} remboursé par {Utilisateur}",id,user.Email);
    }
}
