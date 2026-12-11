# Recette du projet hôtel

Utiliser une base de démonstration et des comptes dédiés. Les résultats « phase 4/5/6 » proviennent des essais de ces phases. Ils restent distincts d’un nouvel essai manuel sur la version finale. « À exécuter » indique un résultat ouvert.

## Tests xUnit

Depuis la racine, exécuter `dotnet test HotelReservation.sln`. Le test BCrypt fonctionne seul. Les cinq tests marqués **Base=MySQL** sont ignorés si **HOTEL_TEST_MYSQL** est absent.

Pour les exécuter, créer une base indépendante dont le nom commence par **hotel_test_**. Dans une copie temporaire de **Database/hotel_schema.sql**, remplacer les deux références initiales à **hotel_db** par le nom choisi, puis exécuter la copie dans Workbench. Le jeu de démonstration est facultatif. Fournir à **HOTEL_TEST_MYSQL** une chaîne de connexion complète pour cette base dans l’environnement du terminal, puis lancer :

```powershell
dotnet test HotelReservation.sln --configuration Release
dotnet test Hotel.Tests --filter "Base=MySQL"
```

Chaque test MySQL crée des données identifiées par un suffixe unique et nettoie ses lignes. Les tests refusent une base sans le préfixe de test. Pour diagnostiquer un échec, conserver la sortie du test et consulter les journaux locaux.

## Scénarios

| Scénario | Étapes | Résultat attendu | Résultat obtenu |
|---|---|---|---|
| Initialisation et connexion employé | Démarrer avec une table utilisateurs vide et le secret initial, se connecter avec admin@hotel.com. | Compte Admin actif, tableau de bord visible. | Connexion confirmée en phase 3. Tableau de bord testé en phase 5. |
| Connexion incorrecte | Saisir un mauvais mot de passe puis réessayer avec le bon. | Message générique, aucune session sur l’échec. | À exécuter dans WPF. |
| CRUD employés | Ajouter un réceptionniste, modifier son téléphone, filtrer son rôle, supprimer après confirmation. Essayer de supprimer le compte connecté. | Modifications visibles, autosuppression refusée. | À exécuter. |
| Autorisation employés | Se connecter avec le réceptionniste. | Menu Utilisateurs masqué. | À exécuter. |
| CRUD clients | Ajouter un client, modifier sa ville, rechercher son téléphone, supprimer puis réessayer sur un client réservé. | CRUD réussi, suppression liée refusée avec un message. | À exécuter. |
| CRUD types | Créer un type, ajouter deux images et un tarif, changer l’image principale, modifier puis supprimer un type sans chambre. | Données persistées, fin du tarif antérieure au début refusée. | Type créé en phase 3. Images, édition et suppression à exécuter. |
| CRUD chambres | Ajouter une chambre, changer type, étage et statut, filtrer par type et statut puis supprimer. | Numéro unique, données et filtres corrects. | Création validée en phase 3. Édition et suppression à exécuter. |
| Prix sans saison | Réserver trois nuits au prix de base 100. | Total 300. | Réussi, xUnit MySQL. |
| Prix avec saison | Remplacer le tarif de la nuit du milieu par 160. | Total 360, nuit du départ exclue. | Réussi, xUnit MySQL. |
| Chevauchement | Réserver deux nuits puis tenter de reprendre la même chambre sur une nuit commune. | Chambre absente de la recherche, création concurrente séquentiellement revérifiée et refusée. | Réussi, xUnit MySQL. |
| Séjours adjacents | Rechercher la même chambre à partir du départ précédent. | Chambre disponible. | Réussi, xUnit MySQL. |
| Capacité | Demander trois voyageurs pour une chambre de capacité deux. | Refus de création. | Réussi, xUnit MySQL. |
| Code réservation | Créer un séjour et relire la ligne MySQL. | Code RES-yyyyMMdd-XXXX identique au code retourné. | Réussi, xUnit MySQL. |
| Modifier une réservation | Rechercher les disponibilités en excluant le séjour, prolonger et enregistrer. | Chambre actuelle proposée et montant recalculé. | Réussi côté service en phase 4. |
| Statut et occupation | Confirmer, enregistrer l’arrivée, terminer puis consulter la chambre. | EnCours → Occupee, Terminee → Disponible. | Réussi côté service en phase 4. |
| Annulation bureau | Annuler un séjour confirmé. Essayer ensuite de modifier un séjour terminé. | Annulation persistée et séjour clôturé protégé. | À exécuter dans WPF. |
| Paiement supérieur au solde | Payer 80 sur un séjour à 100 puis tenter 30. | Deuxième paiement refusé, solde 20. | Réussi côté service en phase 4. |
| Remboursement | Rembourser le paiement valide puis rouvrir la fiche. | Total payé et solde recalculés. | Réussi côté service en phase 4. |
| Alertes | Créer un séjour proche, lancer deux générations, marquer une alerte puis toutes comme lues. | Nouvelle réservation, arrivée ou solde selon les conditions, pas de doublons, compteur actualisé. | Génération et marquage vérifiés en phase 4. |
| Listes et pagination | Préparer 12 lignes et tester recherche, filtre, tri et page suivante dans chaque module. | 10 lignes au maximum par page, résultat trié et filtré côté MySQL. | Requêtes revues. Parcours des sept grilles à exécuter. |
| Export Excel et CSV | Filtrer une liste ayant plus de 10 résultats et exporter dans les deux formats. | Toutes les lignes filtrées sont exportées avec en-têtes. | Formats testés en phase 5. Comparaison des fichiers aux filtres WPF à exécuter. |
| Import valide | Importer deux clients distincts depuis le modèle CSV puis essayer un XLSX. | Compteur exact et clients visibles. | Services CSV et XLSX testés en phase 5. |
| Import invalide | Mettre un doublon après une ligne valide. | Numéro de ligne, message explicite et aucune ligne ajoutée. | Rollback vérifié en phase 5. |
| QR | Enregistrer le PNG d’une fiche et le scanner avec un téléphone. | Code scanné identique à la réservation. | Génération PNG vérifiée en phase 5. Scan à exécuter. |
| PDF | Enregistrer le bon puis vérifier client, dates, QR, payé et solde. | Document lisible et montants conformes. | Génération testée en phase 5. Inspection visuelle à exécuter. |
| Email réussi | Configurer un SMTP réel, réserver puis regarder la boîte et l’historique. | Confirmation reçue avec PDF, état Envoye. | À exécuter avec une boîte autorisée. |
| Email en échec | Utiliser une configuration SMTP de test invalide, créer une réservation. | Séjour conservé, message discret et état Echec. | Vérifié en phases 5 et 6. |
| Tableau de bord | Charger, actualiser après paiement, comparer cartes et mois au contenu MySQL. | Sept indicateurs et trois graphiques. | Chargement vérifié en phase 5. Rendu après mise à jour LiveCharts à contrôler. |
| Inscription et connexion web | Inscrire un client, se déconnecter, se reconnecter lors d’une réservation. | Compte unique, retour au récapitulatif. | Réussi par HTTP en phase 6. |
| Activation d’un client existant | Inscrire un client créé au bureau, ouvrir le lien envoyé et choisir Confirmer. | Activation unique, connexion possible, lien expiré refusé. | À exécuter avec SMTP réel. |
| Recherche publique | Indiquer dates et voyageurs, comparer les chambres libres et les photos du bureau. | Capacité et disponibilité respectées, montant pour le séjour. | Recherche testée en phase 6. Photos partagées à vérifier. |
| Réservation web | Confirmer le récapitulatif puis ouvrir Mes réservations. | Code créé, source FrontOffice et alerte bureau. | Création et liste vérifiées par HTTP en phase 6. |
| Dernière chambre dans deux navigateurs | Deux clients ouvrent le même récapitulatif. Confirmer dans les deux sessions. | Une seule création, second client invité à rechercher de nouveau. | Refus au niveau service vérifié. Double session manuelle à exécuter. |
| PDF web et isolation | Télécharger son bon, puis tenter le même détail et PDF depuis un second compte. | PDF pour le propriétaire, HTTP 404 pour le second compte. | Vérifié en phase 6. |
| Annulation web | Annuler un séjour à plus de 48 h puis essayer à moins de 48 h. | Premier annulé, second refusé, chambre disponible si approprié. | Annulation autorisée vérifiée en phase 6. Limite 48 h à tester manuellement. |
| Profil web | Modifier le téléphone, puis changer le mot de passe avec vérification de l’ancien. | Coordonnées mises à jour, nouveau mot de passe accepté. | Téléphone vérifié en phase 6. Changement de mot de passe à exécuter. |
| Démonstration | Exécuter le seed deux fois dans le même schéma neuf. | Deux réservations de démonstration au total. | Vérifié sur MySQL en phase 7. |
