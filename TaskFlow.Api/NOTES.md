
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
