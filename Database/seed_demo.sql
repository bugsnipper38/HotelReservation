-- Jeu de démonstration autonome. Choisir le schéma cible dans Workbench.
START TRANSACTION;
INSERT INTO types_chambre(libelle,description,capacite,prix_base,equipements)
SELECT 'Démo Double','Chambre pour deux personnes',2,450,'Wi-Fi, climatisation'
WHERE NOT EXISTS(SELECT 1 FROM types_chambre WHERE libelle='Démo Double');
INSERT INTO types_chambre(libelle,description,capacite,prix_base,equipements)
SELECT 'Démo Suite','Suite familiale',4,800,'Wi-Fi, salon'
WHERE NOT EXISTS(SELECT 1 FROM types_chambre WHERE libelle='Démo Suite');
SET @double_id=(SELECT id FROM types_chambre WHERE libelle='Démo Double');
SET @suite_id=(SELECT id FROM types_chambre WHERE libelle='Démo Suite');
INSERT INTO chambres(numero,etage,type_chambre_id)
SELECT d.numero,d.etage,d.type_id FROM
(SELECT 'DEMO101' numero,1 etage,@double_id type_id UNION ALL SELECT 'DEMO102',1,@double_id UNION ALL SELECT 'DEMO201',2,@suite_id) d
WHERE NOT EXISTS(SELECT 1 FROM chambres c WHERE c.numero=d.numero);
INSERT INTO tarifs(type_chambre_id,libelle,date_debut,date_fin,prix_nuit)
SELECT @suite_id,'Démo haute saison',CURRENT_DATE+INTERVAL 30 DAY,CURRENT_DATE+INTERVAL 60 DAY,950
WHERE NOT EXISTS(SELECT 1 FROM tarifs WHERE type_chambre_id=@suite_id AND libelle='Démo haute saison');
INSERT INTO clients(nom,prenom,email,telephone)
SELECT d.nom,d.prenom,d.email,'0600000000' FROM
(SELECT 'Exemple' nom,'Sara' prenom,'sara.demo@example.test' email UNION ALL SELECT 'Exemple','Adam','adam.demo@example.test') d
WHERE NOT EXISTS(SELECT 1 FROM clients c WHERE c.email=d.email);
INSERT INTO reservations(code_reservation,client_id,chambre_id,date_arrivee,date_depart,nb_adultes,statut,montant_total,source)
SELECT d.code,c.id,ch.id,CURRENT_DATE+INTERVAL d.jours DAY,CURRENT_DATE+INTERVAL (d.jours+2) DAY,2,d.statut,t.prix_base*2,'FrontOffice'
FROM (SELECT 'DEMO-SARA' code,'sara.demo@example.test' email,'DEMO101' numero,1 jours,'Confirmee' statut
      UNION ALL SELECT 'DEMO-ADAM','adam.demo@example.test','DEMO201',7,'EnAttente') d
JOIN clients c ON c.email=d.email JOIN chambres ch ON ch.numero=d.numero JOIN types_chambre t ON t.id=ch.type_chambre_id
WHERE NOT EXISTS(SELECT 1 FROM reservations r WHERE r.code_reservation=d.code);
COMMIT;
