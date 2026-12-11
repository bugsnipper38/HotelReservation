using Hotel.Core.Services;
using Hotel.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Web.Controllers;
public sealed class HomeController(IDbContextFactory<HotelDbContext> factory,IReservationService reservations):Controller
{
    [HttpGet]public IActionResult Index()=>View(new Recherche());
    [HttpGet]public async Task<IActionResult> Chambres(Recherche m){
        if(!ModelState.IsValid)return View(m);
        var libres=await reservations.GetChambresDisponiblesAsync(m.Arrivee,m.Depart);
        var choix=libres.GroupBy(x=>x.TypeChambreId).ToDictionary(g=>g.Key,g=>g.First().Id);
        if(choix.Count==0)return View(m);
        await using var db=await factory.CreateDbContextAsync();
        var types=await db.Database.SqlQuery<Offre>($"""
            SELECT t.id,t.libelle,t.description,t.equipements,t.capacite,t.prix_base Prix,
            (SELECT chemin_image FROM images_type_chambre i WHERE i.type_chambre_id=t.id ORDER BY est_principale DESC,i.id LIMIT 1) Image,
            0.00 Total,0 ChambreId FROM types_chambre t WHERE t.capacite>={m.Adultes+m.Enfants}
            """).OrderBy(x=>x.Libelle).ToListAsync();
        foreach(var t in types.Where(x=>choix.ContainsKey(x.Id))){
            t.ChambreId=choix[t.Id];t.Total=await reservations.CalculerMontant(t.Id,m.Arrivee,m.Depart);
            if(t.Image!=null)t.Image="/Images/"+Uri.EscapeDataString(Path.GetFileName(t.Image.Replace('\\','/')));
            m.Offres.Add(t);
        }
        return View(m);
    }
    public IActionResult Erreur(){Response.StatusCode=500;return View();}
}
