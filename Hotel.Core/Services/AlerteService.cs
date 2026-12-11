using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;
public sealed class AlerteService(IDbContextFactory<HotelServiceContext> factory)
{
    public async Task GenererAsync()
    {
        await using var db=await factory.CreateDbContextAsync();
        await db.Database.OpenConnectionAsync();
        var verrou=(await db.Database.SqlQueryRaw<int>("SELECT GET_LOCK('hotel_db.alertes',5) Value").ToListAsync()).Single();
        if(verrou!=1)return;
        try{
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO alertes(type_alerte,message,reservation_id)
                SELECT candidats.type,CONCAT(candidats.texte,' · ',r.code_reservation),r.id
                FROM v_reservations_detail r
                JOIN (SELECT 'ArriveeProche' type,'Arrivée proche' texte UNION ALL SELECT 'DepartProche','Départ du jour'
                      UNION ALL SELECT 'PaiementEnRetard','Solde à régler') candidats
                ON (candidats.type='ArriveeProche' AND r.statut='Confirmee' AND r.date_arrivee BETWEEN CURRENT_DATE AND CURRENT_DATE+INTERVAL 1 DAY)
                OR (candidats.type='DepartProche' AND r.statut='EnCours' AND r.date_depart=CURRENT_DATE)
                OR (candidats.type='PaiementEnRetard' AND r.statut<>'Annulee' AND r.date_arrivee<CURRENT_DATE+INTERVAL 2 DAY AND r.montant_total>r.total_paye)
                WHERE NOT EXISTS(SELECT 1 FROM alertes a WHERE a.reservation_id=r.id AND a.type_alerte=candidats.type)
                """);
        }finally{await db.Database.ExecuteSqlRawAsync("DO RELEASE_LOCK('hotel_db.alertes')");}
    }

    public async Task<int> NonLuesAsync(){
        await using var db=await factory.CreateDbContextAsync();
        return await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) Value FROM alertes WHERE lue=0").SingleAsync();
    }
    public async Task MarquerAsync(int? id){
        await using var db=await factory.CreateDbContextAsync();
        if(id.HasValue)await db.Database.ExecuteSqlAsync($"UPDATE alertes SET lue=1 WHERE id={id.Value} AND lue=0");
        else await db.Database.ExecuteSqlRawAsync("UPDATE alertes SET lue=1 WHERE lue=0");
    }
}
