using System.Security.Cryptography;
using Hotel.Core.Services;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using Xunit;

namespace Hotel.Tests;

public sealed class MotsDePasseTests
{
    [Fact]
    public void BCrypt_verifie_le_secret_et_rejette_un_secret_different()
    {
        var service=new PasswordService();
        string secret=Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var hash=service.Hash(secret);
        Assert.NotEqual(secret,hash);
        Assert.True(service.Verify(secret,hash));
        Assert.False(service.Verify(secret+"x",hash));
        Assert.NotEqual(hash,service.Hash(secret));
    }
}

internal sealed class MySqlFactAttribute : FactAttribute
{
    public MySqlFactAttribute()
    {
        if(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("HOTEL_TEST_MYSQL")))
            Skip="Nécessite HOTEL_TEST_MYSQL et une base hotel_test_* initialisée.";
    }
}

[Trait("Base","MySQL")]
public sealed class ReservationsTests : IAsyncLifetime
{
    private HotelServiceContext? contexte;
    private ReservationService service=null!;
    private int client,type,chambre,reservation;
    private readonly DateOnly debut=new(2030,6,1);
    private sealed class Fabrique(DbContextOptions<HotelServiceContext> options):IDbContextFactory<HotelServiceContext>
    {
        public HotelServiceContext CreateDbContext()=>new(options);
    }
    public async Task InitializeAsync()
    {
        var chaine=Environment.GetEnvironmentVariable("HOTEL_TEST_MYSQL")!;
        if(!new MySqlConnectionStringBuilder(chaine).Database.StartsWith("hotel_test_",StringComparison.Ordinal))
            throw new InvalidOperationException("Utiliser une base de test dédiée hotel_test_*.");
        var options=new DbContextOptionsBuilder<HotelServiceContext>().UseMySql(chaine,new MySqlServerVersion(new Version(8,0,0))).Options;
        contexte=new(options);service=new(new Fabrique(options));await contexte.Database.OpenConnectionAsync();
        var suffixe=Guid.NewGuid().ToString("N");
        async Task<int> Inserer(FormattableString sql){
            await contexte.Database.ExecuteSqlAsync(sql);
            return (await contexte.Database.SqlQueryRaw<int>("SELECT CAST(LAST_INSERT_ID() AS SIGNED) AS Value").ToListAsync()).Single();
        }
        client=await Inserer($"INSERT INTO clients(nom,prenom,email) VALUES('Test','Client',{suffixe+"@example.test"})");
        type=await Inserer($"INSERT INTO types_chambre(libelle,prix_base,capacite) VALUES({suffixe},100,2)");
        chambre=await Inserer($"INSERT INTO chambres(numero,type_chambre_id) VALUES({suffixe[..10]},{type})");
    }
    public async Task DisposeAsync()
    {
        if(contexte==null)return;
        try{
            await contexte.Database.ExecuteSqlAsync($"DELETE FROM reservations WHERE id={reservation} AND client_id={client}");
            await contexte.Database.ExecuteSqlAsync($"DELETE FROM chambres WHERE id={chambre}");
            await contexte.Database.ExecuteSqlAsync($"DELETE FROM types_chambre WHERE id={type}");
            await contexte.Database.ExecuteSqlAsync($"DELETE FROM clients WHERE id={client}");
        }finally{await contexte.DisposeAsync();}
    }

    [MySqlFact]public async Task Trois_nuits_au_prix_de_base()=>
        Assert.Equal(300m,await service.CalculerMontant(type,debut,debut.AddDays(3)));

    [MySqlFact]public async Task Une_nuit_saisonniere_entre_deux_nuits_normales()
    {
        var nuit=debut.AddDays(1);
        await contexte!.Database.ExecuteSqlAsync($"INSERT INTO tarifs(type_chambre_id,libelle,date_debut,date_fin,prix_nuit) VALUES({type},'Saison',{nuit},{nuit},160)");
        Assert.Equal(360m,await service.CalculerMontant(type,debut,debut.AddDays(3)));
    }

    [MySqlFact]public async Task Disponibilite_exclut_chevauchement_et_autorise_depart_adjacent()
    {
        reservation=(await service.CreerReservationAsync(client,chambre,debut,debut.AddDays(2))).Id;
        Assert.DoesNotContain(await service.GetChambresDisponiblesAsync(debut.AddDays(1),debut.AddDays(3)),c=>c.Id==chambre);
        Assert.Contains(await service.GetChambresDisponiblesAsync(debut.AddDays(2),debut.AddDays(3)),c=>c.Id==chambre);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.CreerReservationAsync(client,chambre,debut,debut.AddDays(1)));
    }

    [MySqlFact]public async Task Code_genere_et_persiste()
    {
        var r=await service.CreerReservationAsync(client,chambre,debut,debut.AddDays(1));reservation=r.Id;
        Assert.Matches(@"^RES-\d{8}-\d{4}$",r.Code);
        Assert.Equal(r.Code,await contexte!.Database.SqlQuery<string>($"SELECT code_reservation AS Value FROM reservations WHERE id={reservation}").SingleAsync());
    }

    [MySqlFact]public async Task Capacite_depassee_refusee()=>
        await Assert.ThrowsAsync<ArgumentException>(()=>service.CreerReservationAsync(client,chambre,debut,debut.AddDays(1),2,1));
}
