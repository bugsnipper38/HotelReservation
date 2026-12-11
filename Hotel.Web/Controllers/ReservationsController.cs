using Hotel.Core.Services;
using Hotel.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Serilog;

namespace Hotel.Web.Controllers;
[Authorize]
public sealed class ReservationsController(IDbContextFactory<HotelDbContext> factory,IReservationService service,IPdfService pdf,Courriers courriers,IConfiguration config):Controller
{
    private int Client=>int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    [HttpGet]public async Task<IActionResult> Reserver(Choix m){
        if(ModelState.IsValid){
            var chambre=(await service.GetChambresDisponiblesAsync(m.Arrivee,m.Depart)).Find(c=>c.Id==m.ChambreId);
            if(chambre==null)ModelState.AddModelError("","Cette chambre vient d’être réservée. Relancez la recherche.");
            else{
                await using var db=await factory.CreateDbContextAsync();
                var capacite=await db.Database.SqlQuery<int>($"SELECT capacite Value FROM types_chambre WHERE id={chambre.TypeChambreId}").SingleAsync();
                if(m.Adultes+m.Enfants>capacite)ModelState.AddModelError("","La capacité de la chambre est insuffisante.");
                else{m.Numero=chambre.Numero;m.Montant=await service.CalculerMontant(chambre.TypeChambreId,m.Arrivee,m.Depart);}
            }
        }return View(m);
    }
    [HttpPost]public async Task<IActionResult> Confirmer(Choix m){
        if(!ModelState.IsValid)return View("Reserver",m);
        try{
            var r=await service.CreerReservationAsync(Client,m.ChambreId,m.Arrivee,m.Depart,m.Adultes,m.Enfants,utilisateurId:null);
            courriers.Ajouter(Client,r.Id);Log.Information("Réservation web {Code} du client {Client}",r.Code,Client);
            return RedirectToAction(nameof(Confirmation),new{id=r.Id});
        }catch(Exception ex)when(ex is ArgumentException or InvalidOperationException or MySqlConnector.MySqlException{Number:1644}){
            Log.Warning(ex,"Réservation refusée pour client {Client}",Client);
            ModelState.AddModelError("","Cette chambre est indisponible ou sa capacité est insuffisante. Relancez la recherche.");return View("Reserver",m);
        }
    }
    [HttpGet]public async Task<IActionResult> Index(string? code,string? statut,string tri="recent",int page=1){
        await using var db=await factory.CreateDbContextAsync();var q=db.Sejours(Client);
        if(!string.IsNullOrWhiteSpace(code))q=q.Where(r=>r.Code.Contains(code.Trim()));
        if(!string.IsNullOrWhiteSpace(statut))q=q.Where(r=>r.Statut==statut);
        q=tri switch{"arrivee"=>q.OrderBy(r=>r.Arrivee).ThenBy(r=>r.Id),"montant"=>q.OrderBy(r=>r.Montant).ThenBy(r=>r.Id),"code"=>q.OrderBy(r=>r.Code),_=>q.OrderByDescending(r=>r.Id)};
        var pages=Math.Max(1,((await q.CountAsync())+9)/10);page=Math.Clamp(page,1,pages);
        return View(new PageSejours(await q.Skip((page-1)*10).Take(10).ToListAsync(),page,pages,code,statut,tri));
    }
    private async Task<Fiche?> Lire(int id){await using var db=await factory.CreateDbContextAsync();return await db.Sejours(Client).SingleOrDefaultAsync(x=>x.Id==id);}
    [HttpGet]public async Task<IActionResult> Detail(int id)=>await Lire(id) is Fiche r?View(r):NotFound();
    [HttpGet]public async Task<IActionResult> Confirmation(int id)=>await Lire(id) is Fiche r?View(r):NotFound();
    [HttpGet]public async Task<IActionResult> EtatEmail(int id){
        await using var db=await factory.CreateDbContextAsync();
        if(!await db.Sejours(Client).AnyAsync(r=>r.Id==id))return NotFound();
        var lignes=await db.Database.SqlQuery<string>($"SELECT statut Value FROM emails_envoyes WHERE reservation_id={id} ORDER BY id DESC LIMIT 1").ToListAsync();
        return Json(new{statut=lignes.FirstOrDefault()??"EnCours"});
    }
    [HttpGet]public async Task<IActionResult> Bon(int id){
        var r=await Lire(id);if(r==null)return NotFound();
        var fichier=await Task.Run(()=>pdf.Generer(r.Bon(config["Hotel:Devise"]??"")));Log.Information("PDF {Code} téléchargé par client {Client}",r.Code,Client);
        return File(fichier,"application/pdf",r.Code+".pdf");
    }
    [HttpPost]public async Task<IActionResult> Annuler(int id){
        await using var db=await factory.CreateDbContextAsync();await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var chambres=await db.Database.SqlQuery<int>($"SELECT chambre_id Value FROM reservations WHERE id={id} AND client_id={Client} FOR UPDATE").ToListAsync();
        if(chambres.Count==0)return NotFound();
        var chambre=chambres.Single();
        await db.Database.SqlQuery<int>($"SELECT id Value FROM chambres WHERE id={chambre} FOR UPDATE").ToListAsync();
        var count=await db.Database.ExecuteSqlAsync($"UPDATE reservations SET statut='Annulee' WHERE id={id} AND client_id={Client} AND statut IN ('Confirmee','EnAttente') AND date_arrivee>DATE_ADD(NOW(), INTERVAL 48 HOUR)");
        if(count==1){
            await db.Database.ExecuteSqlAsync($"UPDATE chambres SET statut='Disponible' WHERE id={chambre} AND statut='Occupee' AND NOT EXISTS(SELECT 1 FROM reservations WHERE chambre_id={chambre} AND statut='EnCours')");
            await tx.CommitAsync();Log.Information("Annulation web de {Id} par client {Client}",id,Client);
        }
        TempData["Info"]=count==1?"Réservation annulée.":"L’annulation exige un séjour en attente ou confirmé et une arrivée dans plus de 48 heures.";
        return RedirectToAction(nameof(Detail),new{id});
    }
}
