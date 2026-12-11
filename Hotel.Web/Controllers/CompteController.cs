using Hotel.Core.Services;
using Hotel.Web.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Serilog;

namespace Hotel.Web.Controllers;
public sealed class CompteController(IDbContextFactory<HotelDbContext> factory,IAuthService auth,IPasswordService passwords,
    IDataProtectionProvider protection,IEmailService emails,IConfiguration config):Controller
{
    private int ClientId=>int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private record Activation(int Id,string Email,string Hash);
    private ITimeLimitedDataProtector Jetons=>protection.CreateProtector("Hotel.ActivationClient.v1").ToTimeLimitedDataProtector();
    [HttpGet] public IActionResult Inscription()=>View();
    [HttpPost] public async Task<IActionResult> Inscription(Inscription m)
    {
        if(!ModelState.IsValid)return View(m);
        var email=m.Email.Trim();
        if(System.Text.Encoding.UTF8.GetByteCount(m.Password)>72){ModelState.AddModelError("Password","Le mot de passe dépasse 72 octets.");return View(m);}
        var hash=await Task.Run(()=>passwords.Hash(m.Password));
        await using var db=await factory.CreateDbContextAsync();
        try{
            await db.Database.ExecuteSqlAsync($"INSERT INTO clients(nom,prenom,email,telephone,mot_de_passe_hash) VALUES({m.Nom.Trim()},{m.Prenom.Trim()},{email},{m.Telephone.Trim()},{hash})");
            Log.Information("Inscription d’un client");TempData["Info"]="Compte créé. Vous pouvez vous connecter.";
        }catch(MySqlConnector.MySqlException ex) when(ex.Number==1062){
            var ids=await db.Database.SqlQuery<int>($"SELECT id Value FROM clients WHERE email={email} AND mot_de_passe_hash IS NULL").ToListAsync();
            if(ids.Count==0){ModelState.AddModelError("Email","Cette adresse est déjà associée à un compte.");return View(m);}
            var token=Jetons.Protect(JsonSerializer.Serialize(new Activation(ids.Single(),email,hash)),TimeSpan.FromMinutes(30));
            var origine=config["Hotel:UrlPublique"]??"http://localhost:5142";
            var lien=new Uri(new Uri(origine),Url.Action(nameof(Activer),"Compte",new {token,returnUrl=Retour()})!).AbsoluteUri;
            try{await emails.SendAsync(email,"Activation de votre compte client",$"Pour activer votre compte avec le mot de passe choisi, ouvrez ce lien dans les 30 minutes : {lien}");}
            catch(Exception envoi){Log.Warning(envoi,"Échec de la demande d’activation");ModelState.AddModelError("","L’email d’activation n’a pas pu être envoyé. Réessayez plus tard.");return View(m);}
            TempData["Info"]="Un lien d’activation a été envoyé à votre adresse email.";
        }
        return RedirectToAction(nameof(Connexion),new{returnUrl=Retour()});
    }
    [HttpGet]public IActionResult Activer(string token){ViewBag.Token=token;return View();}
    [HttpPost,ActionName("Activer")]public async Task<IActionResult> ConfirmerActivation(string token)
    {
        try{
            var a=JsonSerializer.Deserialize<Activation>(Jetons.Unprotect(token))!;
            await using var db=await factory.CreateDbContextAsync();
            var n=await db.Database.ExecuteSqlAsync($"UPDATE clients SET mot_de_passe_hash={a.Hash} WHERE id={a.Id} AND email={a.Email} AND mot_de_passe_hash IS NULL");
            TempData["Info"]=n==1?"Compte activé. Connectez-vous.":"Le compte est déjà activé.";
            Log.Information("Activation client {Id}, lignes modifiées {Nombre}",a.Id,n);
        }catch(Exception ex) when(ex is CryptographicException or FormatException or ArgumentException){Log.Warning("Lien d’activation refusé");TempData["Info"]="Lien d’activation invalide ou expiré.";}
        return RedirectToAction(nameof(Connexion),new{returnUrl=Retour()});
    }
    private string? Retour(){var url=Request.Query["returnUrl"].ToString();return Url.IsLocalUrl(url)?url:null;}
    [HttpGet]public IActionResult Connexion()=>View();
    [HttpPost]public async Task<IActionResult> Connexion(Connexion m){
        if(!ModelState.IsValid)return View(m);
        var client=await auth.LoginClientAsync(m.Email,m.Password);
        if(client==null){Log.Information("Connexion client refusée");ModelState.AddModelError("","Email ou mot de passe incorrect");return View(m);}
        var identity=new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,client.Id.ToString()),new Claim(ClaimTypes.Email,client.Email)],CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity),new AuthenticationProperties{IsPersistent=m.Persistant});
        return LocalRedirect(Retour()??"/");
    }
    [Authorize,HttpPost]public async Task<IActionResult> Deconnexion(){await HttpContext.SignOutAsync();return RedirectToAction("Index","Home");}
    public IActionResult Refuse(){Response.StatusCode=403;return View();}
    [Authorize,HttpGet]public async Task<IActionResult> Profil(){
        await using var db=await factory.CreateDbContextAsync();
        var p=await db.Database.SqlQuery<Coordonnees>($"SELECT nom,prenom,COALESCE(telephone,'') telephone FROM clients WHERE id={ClientId}").SingleAsync();
        return View(new Profil{Nom=p.Nom,Prenom=p.Prenom,Telephone=p.Telephone});
    }
    [Authorize,HttpPost]public async Task<IActionResult> Profil(Profil m){
        if(!ModelState.IsValid)return View(m);
        await using var db=await factory.CreateDbContextAsync();
        if(!string.IsNullOrEmpty(m.Nouveau)){
            var ancien=await db.Database.SqlQuery<string>($"SELECT mot_de_passe_hash Value FROM clients WHERE id={ClientId}").SingleAsync();
            if(!passwords.Verify(m.Actuel??"",ancien)){ModelState.AddModelError("Actuel","Mot de passe actuel incorrect.");return View(m);}
            if(System.Text.Encoding.UTF8.GetByteCount(m.Nouveau)>72){ModelState.AddModelError("Nouveau","Le mot de passe dépasse 72 octets.");return View(m);}
            var hash=await Task.Run(()=>passwords.Hash(m.Nouveau));
            if(await db.Database.ExecuteSqlAsync($"UPDATE clients SET nom={m.Nom.Trim()},prenom={m.Prenom.Trim()},telephone={m.Telephone.Trim()},mot_de_passe_hash={hash} WHERE id={ClientId} AND BINARY mot_de_passe_hash={ancien}")==0){ModelState.AddModelError("","Le profil a changé. Rechargez la page.");return View(m);}
        }else await db.Database.ExecuteSqlAsync($"UPDATE clients SET nom={m.Nom.Trim()},prenom={m.Prenom.Trim()},telephone={m.Telephone.Trim()} WHERE id={ClientId}");
        TempData["Info"]="Profil enregistré.";return RedirectToAction(nameof(Profil));
    }
}

