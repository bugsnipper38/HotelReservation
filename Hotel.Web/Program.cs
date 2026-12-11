using Hotel.Core.Services;
using Hotel.Web.Models;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Serilog;

var builder=WebApplication.CreateBuilder(args);
builder.Configuration.AddUserSecrets<Program>(optional:true).AddEnvironmentVariables();
builder.Host.UseSerilog((ctx,log)=>log.MinimumLevel.Override("Microsoft.AspNetCore.Hosting.Diagnostics",Serilog.Events.LogEventLevel.Warning).WriteTo.File("logs/web-.log",rollingInterval:RollingInterval.Day));
builder.Services.AddHotelServices(builder.Configuration);
builder.Services.AddDbContextFactory<HotelDbContext>(o=>o.UseMySql(builder.Configuration.GetConnectionString("Hotel"),new MySqlServerVersion(new Version(8,0,0))));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o=>{
    o.Cookie.Name="Hotel.Client";o.LoginPath="/Compte/Connexion";o.AccessDeniedPath="/Compte/Refuse";o.Cookie.HttpOnly=true;
});
builder.Services.AddControllersWithViews(o=>{o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes=true;o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());});
builder.Services.AddSingleton<Courriers>();builder.Services.AddHostedService(sp=>sp.GetRequiredService<Courriers>());
var app=builder.Build();
if(!app.Environment.IsDevelopment())app.UseHsts();
app.UseExceptionHandler("/Home/Erreur");
app.UseSerilogRequestLogging();app.UseHttpsRedirection();app.UseStaticFiles();
var images=Path.GetFullPath(Environment.ExpandEnvironmentVariables(builder.Configuration["Images:Dossier"]??"Images"),app.Environment.ContentRootPath);
Directory.CreateDirectory(images);
app.UseStaticFiles(new StaticFileOptions{RequestPath="/Images",FileProvider=new PhysicalFileProvider(images)});
app.UseRequestLocalization(new RequestLocalizationOptions().SetDefaultCulture("fr-FR").AddSupportedCultures("fr-FR").AddSupportedUICultures("fr-FR"));
app.UseRouting();app.UseAuthentication();app.UseAuthorization();
app.MapControllerRoute("default","{controller=Home}/{action=Index}/{id?}");
app.Run();
