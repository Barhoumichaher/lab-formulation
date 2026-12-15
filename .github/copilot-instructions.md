# Instructions Copilot du dépôt lab-formulation

## Structure

- `DataService/` : API qui expose les formules ; son `swagger.json` est généré à chaque build.
- `WebApiClient/` : client NSwag de la DataService, publié comme paquet NuGet. `Generated/` ne se modifie jamais à la main.
- `WebApp/` : API qui consomme le paquet client.
- `tests/` : tests xUnit, dont des tests de contrat client ↔ DataService.

## Paquets NuGet internes

Avant d'écrire du code technique, un appel à l'API Formulation ou un DTO, utilise le skill `lab-nugets`.
Avant de modifier Program.cs ou d'enregistrer un service, utilise le skill `lab-startup-di`.
N'invente jamais une méthode : si elle n'est pas dans les fichiers `references/`, elle n'existe pas.