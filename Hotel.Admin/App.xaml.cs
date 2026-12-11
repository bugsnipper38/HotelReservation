using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Hotel.Core.Services;
using System.Windows;
using System.IO;
using Serilog;

namespace Hotel.Admin;
public sealed class SessionUtilisateur { public Identite? Identite {get; set;} }

public partial class App : Application
{
    private IHost? host;
    internal string DossierImages {get;private set;}="";
    internal IServiceProvider Services=>host!.Services;
    private readonly System.Windows.Threading.DispatcherTimer timer=new(){Interval=TimeSpan.FromMinutes(5)};
    private bool generation;
    private readonly HashSet<Task> envois=[];
    internal async void SuivreEnvoi(Task envoi){envois.Add(envoi);try{await envoi;}finally{envois.Remove(envoi);}}
    internal async Task FermerAsync(){timer.Stop();await Task.WhenAll(envois.ToArray());Shutdown();}
    internal event Func<Task>? AlertesActualisees;
    private async Task GenererAlertesAsync(){
        if(generation)return;
        generation=true;
        try{
            await host!.Services.GetRequiredService<AlerteService>().GenererAsync();
            if(AlertesActualisees!=null)await AlertesActualisees();
        }finally{generation=false;}
    }
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Log.Logger = new LoggerConfiguration().WriteTo.File(Path.Combine(AppContext.BaseDirectory,"logs","admin-.log"), rollingInterval:RollingInterval.Day).CreateLogger();
        DispatcherUnhandledException += (_,a) => { Signaler(a.Exception); a.Handled=true; };
        AppDomain.CurrentDomain.UnhandledException += (_,a) => { if(a.ExceptionObject is Exception ex) Signaler(ex); };
        TaskScheduler.UnobservedTaskException += (_,a) => { Signaler(a.Exception); a.SetObserved(); };
        try {
            var builder=Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { ContentRootPath=AppContext.BaseDirectory });
            builder.Configuration.AddJsonFile("appsettings.json",false).AddUserSecrets<App>(optional:true).AddEnvironmentVariables();
            DossierImages=Path.GetFullPath(Environment.ExpandEnvironmentVariables(builder.Configuration["Images:Dossier"]??"Images"),AppContext.BaseDirectory);
            Directory.CreateDirectory(DossierImages);
            var ancien=Path.Combine(AppContext.BaseDirectory,"Images");
            if(Directory.Exists(ancien) && !string.Equals(ancien,DossierImages,StringComparison.OrdinalIgnoreCase))
                await Task.Run(()=>{foreach(var fichier in Directory.EnumerateFiles(ancien)){
                    var cible=Path.Combine(DossierImages,Path.GetFileName(fichier));
                    if(!File.Exists(cible))File.Copy(fichier,cible);
                }});
            builder.Logging.ClearProviders();
            builder.Logging.AddSerilog(Log.Logger);
            builder.Services.AddHotelServices(builder.Configuration);
            builder.Services.AddDbContextFactory<HotelDbContext>(o=>o.UseMySql(builder.Configuration.GetConnectionString("Hotel"),new MySqlServerVersion(new Version(8,0,0))));
            builder.Services.AddSingleton<SessionUtilisateur>();
            host=builder.Build();
            await host.StartAsync();
            using var scope=host.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IAuthService>().CreerAdminParDefautAsync();
            await GenererAlertesAsync();
            timer.Tick+=async(_,_)=>await GenererAlertesAsync();timer.Start();
            Connexion();
        } catch(Exception ex) { Signaler(ex); Shutdown(); }
    }
    internal void Connexion()
    {
        using var scope=host!.Services.CreateScope();
        var session=host.Services.GetRequiredService<SessionUtilisateur>();
        session.Identite=null;
        var login=new LoginWindow(scope.ServiceProvider.GetRequiredService<IAuthService>(),session);
        if(login.ShowDialog()!=true){_=FermerAsync(); return;}
        MainWindow=new MainWindow(host.Services.GetRequiredService<IDbContextFactory<HotelDbContext>>(),session,host.Services.GetRequiredService<IPasswordService>(),scope.ServiceProvider.GetRequiredService<IReservationService>(),host.Services.GetRequiredService<SejourService>(),host.Services.GetRequiredService<AlerteService>());
        MainWindow.Show();
    }
    internal static void Signaler(Exception ex)
    {
        Log.Error(ex,"Erreur du bureau hôtel");
        MessageBox.Show(ex.GetBaseException().Message,"Gestion de l’hôtel",MessageBoxButton.OK,MessageBoxImage.Error);
    }
    protected override void OnExit(ExitEventArgs e){timer.Stop();host?.Dispose(); Log.CloseAndFlush();base.OnExit(e);}
}
