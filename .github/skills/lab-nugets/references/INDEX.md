# Paquets NuGet internes : index

<!-- Fichier généré par tools/NugetCatalog. Ne pas modifier à la main : relancer le générateur. -->

Catalogue généré à partir de 3 paquet(s). Chaque fichier décrit l'API publique d'un paquet : lis le fichier du paquet concerné avant d'écrire du code technique.
Pour configurer une application (`Program.cs` : services, clients d'API, middlewares, endpoints), lis INJECTION-DEPENDANCES.md.
Si un paquet apparaît en plusieurs versions, utilise le fichier de la version référencée par le `.csproj` du projet sur lequel tu travailles (voir PROJETS.md s'il existe).

| Paquet | Version | À quoi il sert | Fichier |
| --- | --- | --- | --- |
| `Lab.Formulation.WebApiClient` | 1.0.0 | Client de l'API Formulation DataService, généré par NSwag. | [Lab.Formulation.WebApiClient.md](Lab.Formulation.WebApiClient.md) |
| `Lab.Platform.Caching` | 1.0.0 | Cache distribué : lire une valeur ou la calculer et la stocker. | [Lab.Platform.Caching.md](Lab.Platform.Caching.md) |
| `Lab.Platform.Hosting` | 1.0.0 | Démarrage des API : environnement, exceptions, santé, repositories. | [Lab.Platform.Hosting.md](Lab.Platform.Hosting.md) |

## Endpoints des API internes (clients NSwag)

Pour appeler un de ces endpoints, utilise la méthode du client indiquée. N'écris pas d'appel HttpClient à la main et ne recrée pas les DTO.

| Endpoint | Méthode du client | Paquet | Rôle |
| --- | --- | --- | --- |
| `GET api/price-currencies?username={username}` | `FormulationWebApiClient.PriceCurrenciesAsync` | `Lab.Formulation.WebApiClient` 1.0.0 |  |
| `GET api/formulas` | `FormulationWebApiClient.GetFormulasAsync` | `Lab.Formulation.WebApiClient` 1.0.0 |  |
| `POST api/formulas` | `FormulationWebApiClient.CreateFormulaAsync` | `Lab.Formulation.WebApiClient` 1.0.0 |  |
| `GET api/formulas/{id}` | `FormulationWebApiClient.GetFormulaAsync` | `Lab.Formulation.WebApiClient` 1.0.0 |  |

## Tous les types publics

| Type | Nature | Paquet | Rôle |
| --- | --- | --- | --- |
| `Lab.Formulation.WebApiClient.ApiException` | exception d'API, NSwag | `Lab.Formulation.WebApiClient` |  |
| `Lab.Formulation.WebApiClient.ApiException<TResult>` | exception d'API, NSwag | `Lab.Formulation.WebApiClient` |  |
| `Lab.Formulation.WebApiClient.CreateFormulaRequest` | DTO, NSwag | `Lab.Formulation.WebApiClient` |  |
| `Lab.Formulation.WebApiClient.FormulaDto` | DTO, NSwag | `Lab.Formulation.WebApiClient` |  |
| `Lab.Formulation.WebApiClient.FormulaStatus` | énumération, NSwag | `Lab.Formulation.WebApiClient` |  |
| `Lab.Formulation.WebApiClient.FormulationWebApiClient` | client d'API, NSwag | `Lab.Formulation.WebApiClient` |  |
| `Lab.Formulation.WebApiClient.IFormulationWebApiClient` | interface de client d'API, NSwag | `Lab.Formulation.WebApiClient` |  |
| `Lab.Formulation.WebApiClient.ProblemDetails` | DTO, NSwag | `Lab.Formulation.WebApiClient` |  |
| `Lab.Formulation.WebApiClient.ServicesExtensions` | classe statique | `Lab.Formulation.WebApiClient` |  |
| `Lab.Platform.Caching.CachingExtensions` | classe statique | `Lab.Platform.Caching` |  |
| `Lab.Platform.Caching.ILabCache` | interface | `Lab.Platform.Caching` | Cache partagé par toutes les API de la plateforme. |
| `Lab.Platform.Hosting.ExceptionHandlingExtensions` | classe statique | `Lab.Platform.Hosting` |  |
| `Lab.Platform.Hosting.HostingExtensions` | classe statique | `Lab.Platform.Hosting` |  |
| `Lab.Platform.Hosting.ILabExceptionHandler<TException>` | interface | `Lab.Platform.Hosting` | Transforme une exception métier en réponse d'erreur ProblemDetails. |
| `Lab.Platform.Hosting.LabEnvironment` | record | `Lab.Platform.Hosting` | Environnement courant de l'application (Development, Recette, Production…). |
