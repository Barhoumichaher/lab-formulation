# Démarrage d'une application : méthodes fournies par les paquets internes

<!-- Fichier généré par tools/NugetCatalog. Ne pas modifier à la main : relancer le générateur. -->

Ces méthodes enregistrent des services, des clients d'API, des middlewares ou des endpoints.
Dans `Program.cs`, utilise-les au lieu d'enregistrer les mêmes services à la main (`AddScoped`, `AddHttpClient`, `AddAuthentication`…).
Les paramètres et leurs valeurs par défaut sont ceux de la version du paquet indiquée. Le détail du paquet est dans son fichier de catalogue.

## Hôte : `builder` (avant `Build()`)

| Méthode | Signature | Paquet | Rôle |
| --- | --- | --- | --- |
| `AddLabEnvironment` | `IHostApplicationBuilder AddLabEnvironment(this IHostApplicationBuilder builder)` | `Lab.Platform.Hosting` 1.0.0 ([fichier](../../lab-nugets/references/Lab.Platform.Hosting.md)) | Enregistre `LabEnvironment`. |

## Services : `builder.Services` (avant `Build()`)

| Méthode | Signature | Paquet | Rôle |
| --- | --- | --- | --- |
| `ConfigureFormulationClient` | `IHttpClientBuilder ConfigureFormulationClient(this IServiceCollection services, IConfiguration configuration, bool withDelegation)` | `Lab.Formulation.WebApiClient` 1.0.0 ([fichier](../../lab-nugets/references/Lab.Formulation.WebApiClient.md)) | Enregistre IFormulationWebApiClient. |
| `AddLabDistributedCache` | `IServiceCollection AddLabDistributedCache(this IServiceCollection services)` | `Lab.Platform.Caching` 1.0.0 ([fichier](../../lab-nugets/references/Lab.Platform.Caching.md)) | Enregistre `ILabCache` (cache en mémoire dans cette version). |
| `AddLabExceptionHandler<TException, THandler>` | `IServiceCollection AddLabExceptionHandler<TException, THandler>(this IServiceCollection services)` | `Lab.Platform.Hosting` 1.0.0 ([fichier](../../lab-nugets/references/Lab.Platform.Hosting.md)) | Associe un type d'exception à son gestionnaire. |
| `AddLabHealthChecks` | `IServiceCollection AddLabHealthChecks(this IServiceCollection services)` | `Lab.Platform.Hosting` 1.0.0 ([fichier](../../lab-nugets/references/Lab.Platform.Hosting.md)) | Ajoute les contrôles de santé (voir `MapLabHealthChecks`). |
| `AddLabRepositories` | `IServiceCollection AddLabRepositories(this IServiceCollection services)` | `Lab.Platform.Hosting` 1.0.0 ([fichier](../../lab-nugets/references/Lab.Platform.Hosting.md)) | Enregistre en Scoped chaque classe « XxxRepository » de l'assembly QUI APPELLE cette méthode, avec son interface « IXxxRepository ». |

## Pipeline (middlewares) : `app` (après `Build()`)

| Méthode | Signature | Paquet | Rôle |
| --- | --- | --- | --- |
| `UseLabExceptionHandling` | `IApplicationBuilder UseLabExceptionHandling(this IApplicationBuilder app)` | `Lab.Platform.Hosting` 1.0.0 ([fichier](../../lab-nugets/references/Lab.Platform.Hosting.md)) | Active la gestion des exceptions. |

## Endpoints : `app` ou un groupe de routes

| Méthode | Signature | Paquet | Rôle |
| --- | --- | --- | --- |
| `MapLabHealthChecks` | `IEndpointConventionBuilder MapLabHealthChecks(this IEndpointRouteBuilder endpoints, string pattern = "/health")` | `Lab.Platform.Hosting` 1.0.0 ([fichier](../../lab-nugets/references/Lab.Platform.Hosting.md)) | Expose les contrôles de santé (par défaut sur /health). |

