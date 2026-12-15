---
name: "lab-nugets"
description: "À utiliser AVANT d'écrire du code qui appelle une API interne (Formulation, DataService, client NSwag, DTO, endpoint HTTP, formules, devises de prix), et avant tout code technique (cache, gestion des erreurs, environnement, santé, repositories). Les paquets NuGet internes Lab.* fournissent déjà ces fonctionnalités ; ce skill indique lesquelles utiliser au lieu de les réécrire."
---

# Paquets NuGet internes Lab.*

Les paquets `Lab.Platform.*` (dépôt lab-platform-nugets) et `Lab.Formulation.WebApiClient` (dossier WebApiClient)
sont publiés sur GitHub Packages. Leur API complète est décrite dans `references/`, généré par `tools/update-catalog.ps1`.
Ne modifie pas ces fichiers à la main.

## Règle principale

**Ne réimplémente jamais une fonctionnalité qui existe dans un paquet interne.**

1. Lis `references/PROJETS.md` : version de chaque paquet utilisée par le projet concerné.
2. Lis `references/INDEX.md` : paquets, table **Endpoints des API internes**, liste des types.
3. Lis le fichier du paquet concerné pour la signature exacte.
4. Utilise ce type et cite dans ta réponse le paquet, le type et la méthode.
5. Si rien ne correspond, dis-le explicitement avant d'écrire ton propre code.

N'invente jamais un nom de méthode, de propriété ou de route : s'il n'apparaît pas dans `references/`, il n'existe pas.

## Appeler l'API Formulation

- N'écris jamais d'appel `HttpClient` à la main : utilise `IFormulationWebApiClient` (table des endpoints de `INDEX.md`).
- Ne recrée jamais un DTO (`FormulaDto`, `CreateFormulaRequest`, `FormulaStatus`) : utilise ceux du client.
- Injecte l'interface `IFormulationWebApiClient`. Pour l'enregistrer, voir le skill `lab-startup-di`.
- Erreurs : le client lève `ApiException` (propriété `StatusCode`). Pour un 404, c'est `ApiException<ProblemDetails>`,
  qui dérive d'`ApiException` : dans les tests, utilise `Assert.ThrowsAnyAsync<ApiException>`.
- Ne modifie jamais `WebApiClient/Generated/` : le client est régénéré depuis `DataService/swagger/swagger.json` à chaque build.

## Pièges connus

- Le client contient sa propre classe `ProblemDetails`. Dans un fichier qui utilise aussi celle d'ASP.NET Core, écris
  `using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;`.
- Après une modification de la DataService, compile la solution : `swagger.json` puis le client sont régénérés. Commite les deux.