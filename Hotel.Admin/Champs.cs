namespace Hotel.Admin;

internal static class Champs
{
    public static readonly string[] Roles=["Admin","Receptionniste","Comptable"];
    public static readonly string[] Statuts=["Disponible","Occupee","Maintenance","HorsService"];
    public static string Titre(string nom)=>nom switch {
        "Prenom"=>"Prénom","TypeChambreId"=>"Type de chambre","Numero"=>"Numéro","Etage"=>"Étage",
        "CinPasseport"=>"CIN / passeport","Capacite"=>"Capacité","Equipements"=>"Équipements",
        "PrixBase"=>"Prix de base","Libelle"=>"Libellé","Telephone"=>"Téléphone","Role"=>"Rôle",
        "TotalPaye"=>"Total payé","Arrivee"=>"Arrivée","Depart"=>"Départ","Reference"=>"Référence",
        "DateDebut"=>"Début","DateFin"=>"Fin","PrixNuit"=>"Prix par nuit", _=>nom };
    public static string[] Liste(Type t)=>t==typeof(Utilisateur)?["Nom","Prenom","Email","Telephone","Role","Actif"]:
        t==typeof(Client)?["Nom","Prenom","Email","Telephone","Ville","Pays"]:
        t==typeof(Chambre)?["Numero","Etage","TypeChambreId","Statut"]:["Libelle","Capacite","PrixBase","Equipements"];
}
