CREATE DATABASE hotel_db CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
USE hotel_db;
CREATE TABLE utilisateurs (
    id              INT AUTO_INCREMENT PRIMARY KEY,
    nom             VARCHAR(80)  NOT NULL,
    prenom          VARCHAR(80)  NOT NULL,
    email           VARCHAR(150) NOT NULL UNIQUE,
    mot_de_passe_hash VARCHAR(255) NOT NULL,
    role            ENUM('Admin','Receptionniste','Comptable') NOT NULL DEFAULT 'Receptionniste',
    telephone       VARCHAR(20),
    actif           TINYINT(1)   NOT NULL DEFAULT 1,
    date_creation   DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP
) ENGINE=InnoDB;
CREATE TABLE clients (
    id              INT AUTO_INCREMENT PRIMARY KEY,
    nom             VARCHAR(80)  NOT NULL,
    prenom          VARCHAR(80)  NOT NULL,
    email           VARCHAR(150) NOT NULL UNIQUE,
    mot_de_passe_hash VARCHAR(255) NULL,           -- NULL si client créé par l'admin sans compte
    telephone       VARCHAR(20),
    cin_passeport   VARCHAR(30),
    adresse         VARCHAR(255),
    ville           VARCHAR(80),
    pays            VARCHAR(80)  DEFAULT 'Maroc',
    date_creation   DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP
) ENGINE=InnoDB;
CREATE TABLE types_chambre (
    id              INT AUTO_INCREMENT PRIMARY KEY,
    libelle         VARCHAR(80)  NOT NULL UNIQUE,   -- Simple, Double, Suite...
    description     TEXT,
    capacite        INT          NOT NULL DEFAULT 2,
    prix_base       DECIMAL(10,2) NOT NULL,         -- prix par nuit par défaut
    equipements     VARCHAR(255)                    -- WiFi, Clim, TV...
) ENGINE=InnoDB;
CREATE TABLE images_type_chambre (
    id              INT AUTO_INCREMENT PRIMARY KEY,
    type_chambre_id INT          NOT NULL,
    chemin_image    VARCHAR(255) NOT NULL,
    est_principale  TINYINT(1)   NOT NULL DEFAULT 0,
    CONSTRAINT fk_img_type FOREIGN KEY (type_chambre_id)
        REFERENCES types_chambre(id) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE tarifs (
    id              INT AUTO_INCREMENT PRIMARY KEY,
    type_chambre_id INT          NOT NULL,
    libelle         VARCHAR(80)  NOT NULL,          -- Haute saison, Été, Ramadan...
    date_debut      DATE         NOT NULL,
    date_fin        DATE         NOT NULL,
    prix_nuit       DECIMAL(10,2) NOT NULL,
    CONSTRAINT fk_tarif_type FOREIGN KEY (type_chambre_id)
        REFERENCES types_chambre(id) ON DELETE CASCADE,
    CONSTRAINT chk_tarif_dates CHECK (date_fin >= date_debut)
) ENGINE=InnoDB;

CREATE TABLE chambres (
    id              INT AUTO_INCREMENT PRIMARY KEY,
    numero          VARCHAR(10)  NOT NULL UNIQUE,
    etage           INT          NOT NULL DEFAULT 0,
    type_chambre_id INT          NOT NULL,
    statut          ENUM('Disponible','Occupee','Maintenance','HorsService') NOT NULL DEFAULT 'Disponible',
    notes           VARCHAR(255),
    CONSTRAINT fk_chambre_type FOREIGN KEY (type_chambre_id)
        REFERENCES types_chambre(id)
) ENGINE=InnoDB;

CREATE TABLE reservations (
    id              INT AUTO_INCREMENT PRIMARY KEY,
    code_reservation VARCHAR(20) NOT NULL UNIQUE,   -- ex: RES-20261205-0001 (utilisé pour le QR Code)
    client_id       INT          NOT NULL,
    chambre_id      INT          NOT NULL,
    date_arrivee    DATE         NOT NULL,
    date_depart     DATE         NOT NULL,
    nb_adultes      INT          NOT NULL DEFAULT 1,
    nb_enfants      INT          NOT NULL DEFAULT 0,
    statut          ENUM('EnAttente','Confirmee','EnCours','Terminee','Annulee') NOT NULL DEFAULT 'EnAttente',
    montant_total   DECIMAL(10,2) NOT NULL DEFAULT 0,
    source          ENUM('BackOffice','FrontOffice') NOT NULL DEFAULT 'FrontOffice',
    utilisateur_id  INT NULL,                        -- employé qui a créé (si back-office)
    remarques       VARCHAR(500),
    date_creation   DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_res_client  FOREIGN KEY (client_id)  REFERENCES clients(id),
    CONSTRAINT fk_res_chambre FOREIGN KEY (chambre_id) REFERENCES chambres(id),
    CONSTRAINT fk_res_user    FOREIGN KEY (utilisateur_id) REFERENCES utilisateurs(id) ON DELETE SET NULL,
    CONSTRAINT chk_res_dates  CHECK (date_depart > date_arrivee),
    INDEX idx_res_dates (chambre_id, date_arrivee, date_depart),
    INDEX idx_res_statut (statut)
) ENGINE=InnoDB;


CREATE TABLE paiements (
    id              INT AUTO_INCREMENT PRIMARY KEY,
    reservation_id  INT          NOT NULL,
    montant         DECIMAL(10,2) NOT NULL,
    mode_paiement   ENUM('Especes','Carte','Virement','Cheque') NOT NULL,
    statut          ENUM('EnAttente','Valide','Rembourse','Refuse') NOT NULL DEFAULT 'Valide',
    reference       VARCHAR(80),
    date_paiement   DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_pay_res FOREIGN KEY (reservation_id)
        REFERENCES reservations(id) ON DELETE CASCADE
) ENGINE=InnoDB;


CREATE TABLE alertes (
    id              INT AUTO_INCREMENT PRIMARY KEY,
    type_alerte     ENUM('ArriveeProche','DepartProche','PaiementEnRetard','Maintenance','NouvelleReservation') NOT NULL,
    message         VARCHAR(255) NOT NULL,
    reservation_id  INT NULL,
    chambre_id      INT NULL,
    lue             TINYINT(1)   NOT NULL DEFAULT 0,
    date_creation   DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_alerte_res FOREIGN KEY (reservation_id) REFERENCES reservations(id) ON DELETE CASCADE,
    CONSTRAINT fk_alerte_ch  FOREIGN KEY (chambre_id)     REFERENCES chambres(id)      ON DELETE CASCADE
) ENGINE=InnoDB;


CREATE TABLE emails_envoyes (
    id              INT AUTO_INCREMENT PRIMARY KEY,
    destinataire    VARCHAR(150) NOT NULL,
    sujet           VARCHAR(200) NOT NULL,
    statut          ENUM('Envoye','Echec') NOT NULL,
    erreur          VARCHAR(500),
    reservation_id  INT NULL,
    date_envoi      DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_mail_res FOREIGN KEY (reservation_id) REFERENCES reservations(id) ON DELETE SET NULL
) ENGINE=InnoDB;



DELIMITER $$

CREATE TRIGGER trg_reservation_no_overlap
BEFORE INSERT ON reservations
FOR EACH ROW
BEGIN
    IF NEW.statut <> 'Annulee' AND EXISTS (
        SELECT 1 FROM reservations r
        WHERE r.chambre_id = NEW.chambre_id
          AND r.statut NOT IN ('Annulee','Terminee')
          AND NEW.date_arrivee < r.date_depart
          AND NEW.date_depart  > r.date_arrivee
    ) THEN
        SIGNAL SQLSTATE '45000'
        SET MESSAGE_TEXT = 'Chambre deja reservee pour cette periode';
    END IF;
END$$

DELIMITER ;


CREATE VIEW v_reservations_detail AS
SELECT r.id, r.code_reservation, r.date_arrivee, r.date_depart, r.statut, r.montant_total,
       CONCAT(c.prenom, ' ', c.nom) AS client, c.email AS client_email,
       ch.numero AS chambre, t.libelle AS type_chambre,
       COALESCE(SUM(CASE WHEN p.statut = 'Valide' THEN p.montant END), 0) AS total_paye
FROM reservations r
JOIN clients c        ON c.id = r.client_id
JOIN chambres ch      ON ch.id = r.chambre_id
JOIN types_chambre t  ON t.id = ch.type_chambre_id
LEFT JOIN paiements p ON p.reservation_id = r.id
GROUP BY r.id, r.code_reservation, r.date_arrivee, r.date_depart, r.statut, r.montant_total,
         c.prenom, c.nom, c.email, ch.numero, t.libelle;