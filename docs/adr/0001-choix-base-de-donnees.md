# ADR-0001 : Choix de SQL Server

* Statut : Accepté
* Date : 2026-11-17
* Décideurs : Équipe Backend
* Ticket associé : #42
## 1. Contexte et problématique

Nous développons TaskFlow, une application
de gestion de projets et de tâches.

Nous avons besoin d'une base de données
pour stocker les utilisateurs, les projets
et les tâches.

Nous devons choisir un système de gestion
de base de données adapté à notre projet.
## 2. Options envisagées

- Option 1 : SQL Server
- Option 2 : PostgreSQL
- Option 3 : MySQL
## 3. Décision retenue

Nous avons choisi SQL Server
car il répond aux besoins de notre application
et s'intègre avec Entity Framework Core.
## 4. Conséquences

- Positives : bonne intégration avec EF Core.
- Négatives : nécessité de configurer SQL Server.
- Actions à mener : créer la base de données
  et configurer la chaîne de connexion.
