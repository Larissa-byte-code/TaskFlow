
DTO signifie Data Transfer 
Object (Objet de Transfert de Données).

Son rôle est de transporter uniquement les données
nécessaires entre le client (React, Angular, mobile...) et l'API.

Base SQL
     │
     ▼
Entity (class C#)
     │
     ▼
DTO (class C#)
     │
     ▼
JSON
     │
     ▼
Interface TypeScript

Backend → class (Entity, DTO)
Frontend → interface (pour typer les données JSON)

-
À retenir : ProjectId dans TaskItem est la clé étrangère, tandis que Project project est la propriété de navigation. En  Entity Framework Core, une propriété de navigation permet d'accéder à un objet d'une autre entité associé à l'entité actuelle. 
On peut ecrire TaskItem.Project.Name
-
CREATION BASE

   
Dans ASP.NET Core, il existe deux approches principales pour créer la base de données SQL Server.
Les deux approches
. Code first
     Tu crées tes classes C# (User, Project, TaskItem), puis tu utilises les migrations pour créer ou mettre à jour les tables SQL Server
     --Créer une migration:dotnet ef migrations add InitialCreate
     --Appliquer la migration:dotnet ef database update
. Database First
     Tu crées d'abord la base et les tables dans SQL Server Management Studio (SSMS), puis tu génères les classes C# à partir de la base existante.
-


Team	-------Le groupe lui-même. Une seule ligne par groupe.
TeamMember----	L’appartenance : une ligne dit « cette personne est dans ce groupe, avec ce rôle ».
ProjectMember----	La participation : une ligne dit « cette personne travaille sur ce projet, avec ce rôle ».

Team est le groupe, pas une personne. Et TeamMember n’est pas une personne non plus : c’est la liaison entre une personne et un groupe.

Un exemple avec de vraies données

Les personnes (table Users) :

Id	Nom
1	Rasoa
2	Hery
3	Fanja

Le groupe (table Teams) :

Id	Nom
1	Équipe Web

Qui est dans le groupe (table TeamMembers) :

TeamId	UserId	Role
1	         1	Responsable
1	         2	Membre
1	         3	Membre

Lecture : « Dans l’Équipe Web, Rasoa est responsable, Hery et Fanja sont membres. »

Les projets de ce groupe (table Projects) :

Id	Nom	          TeamId
1	Site vitrine	     1
2	Application mobile	1

Qui travaille sur quel projet (table ProjectMembers) :

ProjectId	     UserId	Role
1	          1 (Rasoa)	ChefDeProjet
1	          2 (Hery)	Developpeur
1	          3 (Fanja)	Developpeur
2	          3 (Fanja)	ChefDeProjet
2	          2 (Hery)	Developpeur
-
Si on supprime...	     Ce qui arrive
Un utilisateur	          Refusé s’il a créé une tâche, un projet ou une équipe, s’il est assigné ou membre quelque part
Une équipe	          Refusé tant qu’elle a des projets. Sinon, ses appartenances partent avec elle
Un projet	               Ses tâches et ses membres partent avec lui
Une tâche	               Son historique part avec elle
-
FakeCurrentUser/ICurrentUser.cs

le service FakeCurrentUser sert à simuler l'utilisateur actuellement connecté à l'application, sans avoir besoin de mettre en place une authentification réelle pour le moment.
-
DTOs
un DTO sert à définir quelles données ton API accepte de recevoir ou renvoie au client, sans exposer directement toute ton entité de base de données.

DTO signifie Data Transfer Object, c'est-à-dire « objet de transfert de données ».
Le DTO te permet de choisir précisément les propriétés que le client a le droit d'envoyer.
1. Client

Envoie le JSON à l'API

2. CreateProjectRequest

Reçoit les données et permet de valider leur format

3. Contrôleur

Vérifie notamment que l'équipe existe et détermine le créateur

4. Entité Project

Est créée puis enregistrée avec Entity Framework Core
--Project — l'entité
Représente le projet dans ton modèle métier et dans la base de données. Elle peut contenir Id, CreatedById et les propriétés de navigation.


- CreateProjectRequest — le DTO
Représente les données que le client est autorisé à fournir pour créer un projet. Il permet de contrôler les entrées et de ne pas exposer directement toutes les propriétés de l'entité.

Entité	Propriété	          Ce qu'elle représente

TaskItem	Project	          Le projet auquel appartient la tâche
TaskItem	CreatedBy	          L'utilisateur qui a créé la tâche
TaskItem	Assignee	          L'utilisateur auquel la tâche est assignée
Project	CreatedBy	          L'utilisateur qui a créé le projet
User	     CreatedTasks	     Les tâches créées par cet utilisateur
User	     AssignedTasks	     Les tâches assignées à cet utilisateur