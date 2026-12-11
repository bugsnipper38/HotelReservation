using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Hotel.Core.Services;

public sealed class HotelServiceContext(DbContextOptions<HotelServiceContext> options) : DbContext(options) { }

public static class HotelServices
{
    public static IServiceCollection AddHotelServices(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = configuration.GetConnectionString("Hotel")
            ?? throw new InvalidOperationException("ConnectionStrings:Hotel est requis.");
        services.AddDbContextFactory<HotelServiceContext>(o => o.UseMySql(connection, new MySqlServerVersion(new Version(8,0,0))));
        services.Configure<SmtpOptions>(o => {
            var smtp = configuration.GetSection("Smtp");
            o.Serveur = smtp["Serveur"] ?? "";
            o.Port = int.Parse(smtp["Port"] ?? "587");
            o.Utilisateur = smtp["Utilisateur"] ?? "";
            o.MotDePasse = smtp["MotDePasse"] ?? "";
            o.Expediteur = smtp["Expediteur"] ?? o.Utilisateur;
        });
        services.AddSingleton(configuration);
        services.AddSingleton<IPasswordService, PasswordService>();
        services.AddSingleton<IQrCodeService, QrCodeService>();
        services.AddSingleton<IPdfService, PdfService>();
        services.AddSingleton<IExportService, ExportService>();
        services.AddScoped<IImportService, ImportService>();
        services.AddScoped<IEmailService, EmailService>();
        services.AddSingleton<AlerteService>();
        services.AddSingleton<SejourService>();
        services.AddScoped<IReservationService, ReservationService>();
        return services.AddScoped<IAuthService, AuthService>();
    }
}
