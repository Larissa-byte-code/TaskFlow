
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