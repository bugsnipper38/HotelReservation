# HotelReservation

Application universitaire de réservation d’hôtel. Les employés utilisent le bureau Windows et les clients réservent depuis le site. Les deux applications travaillent sur la même base MySQL.

## Fonctionnalités et architecture

| Projet | Rôle |
|---|---|
| Hotel.Admin | Bureau WPF avec CommunityToolkit.Mvvm. Gestion des employés selon leur rôle, clients, chambres, images, tarifs, réservations, paiements, remboursements et alertes. Tableau de bord LiveCharts, import/export et historique des emails. |
| Hotel.Web | Site ASP.NET Core MVC et Bootstrap. Recherche publique, inscription et activation, connexion par cookie, profil, réservation, consultation des séjours personnels, PDF et annulation selon le délai autorisé. |
| Hotel.Core | Services partagés, EF Core 8 avec Pomelo et MySQL 8, BCrypt, MailKit, QuestPDF, QRCoder, ClosedXML, CsvHelper et Serilog. Le tarif est calculé nuit par nuit et la disponibilité est revérifiée à l’enregistrement. |
| Hotel.Tests | Projet de vérification xUnit. Une vérification BCrypt autonome et cinq tests d’intégration MySQL. |

## Prérequis

Windows 10 version 2004 (19041) ou ultérieure pour compiler toute la solution et lancer WPF, SDK .NET 8, MySQL Server 8, MySQL Workbench ou le client mysql, Git et accès à NuGet. Visual Studio avec les charges de travail **Développement Desktop .NET** et **ASP.NET et développement web** permet de lancer les applications depuis l’IDE.

## Installation depuis un clone

1. Remplacer l’adresse du dépôt par celle de l’équipe.

    ```powershell
    git clone <URL-DU-DEPOT> HotelReservation
    cd HotelReservation
    ```

2. Pour une nouvelle installation, ouvrir **Database/hotel_schema.sql** dans MySQL Workbench et l’exécuter. Il crée **hotel_db**, dix tables, le déclencheur de contrôle des chevauchements et la vue **v_reservations_detail**. Sur la base existante du projet, passer directement à la configuration.
3. Pour charger les exemples, sélectionner **hotel_db** comme schéma par défaut puis exécuter **Database/seed_demo.sql** séparément. Il ajoute deux types, trois chambres, un tarif saisonnier, deux clients et deux réservations. Les adresses de démonstration utilisent le domaine réservé example.test.
4. Depuis la racine, créer les deux configurations locales.

    ```powershell
    Copy-Item Hotel.Admin/appsettings.example.json Hotel.Admin/appsettings.json
    Copy-Item Hotel.Web/appsettings.example.json Hotel.Web/appsettings.json
    ```

5. Renseigner le nom de l’hôtel, la devise, le chemin partagé des images et l’adresse publique du site. Pour les valeurs confidentielles, utiliser **Gérer les secrets utilisateur** sur le projet Hotel.Admin ou Hotel.Web dans Visual Studio. Les deux projets partagent le même identifiant de secrets. Renseigner les clés suivantes dans cet éditeur local.

    | Clé | Valeur locale |
    |---|---|
    | ConnectionStrings:Hotel | Chaîne de connexion complète avec serveur, port, base, utilisateur MySQL et mot de passe. |
    | Admin:MotDePasseInitial | Mot de passe choisi pour initialiser le premier administrateur. |
    | Smtp:MotDePasse | Mot de passe d’application du compte d’envoi. |
    | Smtp:Utilisateur et Smtp:Expediteur | Adresse du compte d’envoi et adresse expéditrice autorisée. |

    Les variables d’environnement sont aussi prises en charge, par exemple **ConnectionStrings__Hotel**, **Smtp__MotDePasse** et **HOTEL_ADMIN_PASSWORD**. Les secrets utilisateur .NET servent au développement local et sont conservés dans le profil Windows. En hébergement, injecter les secrets via l’environnement du service.
6. Restaurer les dépendances et compiler.

    ```powershell
    dotnet restore HotelReservation.sln
    dotnet build HotelReservation.sln
    ```

## Démarrage

Ouvrir deux terminaux à la racine de la solution.

```powershell
# Terminal 1 : bureau des employés
dotnet run --project Hotel.Admin
```

```powershell
# Terminal 2 : site des clients
dotnet run --project Hotel.Web --launch-profile http
```

Ouvrir [le site client local](http://localhost:5142). Avec le profil **https**, utiliser [le site local HTTPS](https://localhost:7299). Régler **Hotel:UrlPublique** sur l’adresse que les destinataires pourront ouvrir. Dans Visual Studio, choisir le projet de démarrage ou sélectionner plusieurs projets de démarrage. Fermer les anciennes fenêtres WPF avant une recompilation si Windows signale une DLL verrouillée.

**Premier administrateur.** À la première ouverture du bureau avec une table utilisateurs vide, se connecter avec **admin@hotel.com** et le mot de passe défini dans **Admin:MotDePasseInitial** ou **HOTEL_ADMIN_PASSWORD**. Après création, retirer le secret d’initialisation. Les comptes existants utilisent leur mot de passe enregistré sous forme de hachage BCrypt.

**SMTP Gmail.** Activer la validation en deux étapes et générer un mot de passe d’application si le compte Google le permet. Configurer **Smtp:Serveur** sur **smtp.gmail.com**, **Smtp:Port** sur **587** (STARTTLS), puis renseigner les identifiants avec les secrets utilisateur. Tester avec une boîte de réception contrôlée et consulter **Historique des emails** dans le bureau. [Aide Google sur les mots de passe d’application](https://support.google.com/accounts/answer/185833?hl=fr)

## Fichiers et vérifications

- **Database/** contient le schéma et le jeu de démonstration indépendant.
- **Hotel.Admin/** contient les vues WPF et les requêtes des listes. **Hotel.Web/Controllers**, **Models** et **Views** portent les parcours clients. **Hotel.Core/Services** contient les règles partagées.
- **Images:Dossier** désigne le dossier d’images commun. Par défaut, les deux applications d’un même utilisateur Windows utilisent **%LOCALAPPDATA%/HotelReservation/Images**. En hébergement, donner au bureau l’accès en écriture et au site l’accès en lecture.
- **logs/** reçoit les journaux quotidiens Serilog. Ils se trouvent à côté de l’exécutable du bureau et dans le répertoire de travail du site.
- **TESTS.md** donne les étapes des tests manuels, leurs résultats et la procédure pour exécuter **dotnet test** avec MySQL.
- Pour préparer le premier commit, vérifier les fichiers avec **git status --short**. La configuration réelle, les sorties de compilation, les journaux et les images importées sont exclus par **.gitignore**.

## Équipe

| Membre | Nom et prénom |
|---|---|
| 1 | À compléter |
| 2 | À compléter |
| 3 | À compléter |
| 4 | À compléter |
