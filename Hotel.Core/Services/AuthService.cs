using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Hotel.Core.Services;

public record Identite(int Id, string Email, string Role);
public sealed class CompteLecture
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
    public string? Hash { get; set; }
}
public interface IAuthService
{
    Task<Identite?> LoginUtilisateurAsync(string email, string password);
    Task<Identite?> LoginClientAsync(string email, string password);
    Task CreerAdminParDefautAsync();
}
public sealed class AuthService(IDbContextFactory<HotelServiceContext> factory, IPasswordService passwords, IConfiguration config) : IAuthService
{
    public Task<Identite?> LoginUtilisateurAsync(string email, string password) => LoginAsync(email, password, false);
    public Task<Identite?> LoginClientAsync(string email, string password) => LoginAsync(email, password, true);

    private async Task<Identite?> LoginAsync(string email, string password, bool client)
    {
        await using var db = await factory.CreateDbContextAsync();
        email = email.Trim();
        FormattableString sql = client
            ? (FormattableString)$"SELECT id, email, 'Client' AS Role, mot_de_passe_hash AS Hash FROM clients WHERE email={email}"
            : $"SELECT id, email, role, mot_de_passe_hash AS Hash FROM utilisateurs WHERE actif=1 AND email={email}";
        var compte = (await db.Database.SqlQuery<CompteLecture>(sql).ToListAsync()).SingleOrDefault();
        return compte?.Hash is string hash && await Task.Run(()=>passwords.Verify(password, hash))
            ? new Identite(compte.Id, compte.Email, compte.Role) : null;
    }

    public async Task CreerAdminParDefautAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.OpenConnectionAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var verrou = await db.Database.SqlQueryRaw<int>("SELECT GET_LOCK('hotel_db.initialisation_admin',10) AS Value").ToListAsync();
        if (verrou.Single() != 1) throw new TimeoutException("Initialisation de l’administrateur occupée.");
        try
        {
            if (!(await db.Database.SqlQueryRaw<int>("SELECT id AS Value FROM utilisateurs LIMIT 1").ToListAsync()).Any())
            {
                var secret = Environment.GetEnvironmentVariable("HOTEL_ADMIN_PASSWORD") ?? config["Admin:MotDePasseInitial"]
                    ?? throw new InvalidOperationException("Définir HOTEL_ADMIN_PASSWORD pour initialiser le premier administrateur.");
                var hash = await Task.Run(()=>passwords.Hash(secret));
                await db.Database.ExecuteSqlAsync($"INSERT INTO utilisateurs(nom,prenom,email,mot_de_passe_hash,role) VALUES('Admin','Hotel','admin@hotel.com',{hash},'Admin')");
            }
            await tx.CommitAsync();
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("DO RELEASE_LOCK('hotel_db.initialisation_admin')");
        }
    }
}
