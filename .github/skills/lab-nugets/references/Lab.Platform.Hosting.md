# Lab.Platform.Hosting 1.0.0

<!-- Fichier généré par tools/NugetCatalog. Ne pas modifier à la main : relancer le générateur. -->

> Démarrage des API : environnement, exceptions, santé, repositories.

- **Installation** : `<PackageReference Include="Lab.Platform.Hosting" Version="1.0.0" />`
- **Framework requis** : `Microsoft.AspNetCore.App`
- **Framework cible lu** : `net10.0`
- **Espaces de noms** : `Lab.Platform.Hosting`

## Référence de l'API publique

### Espace de noms `Lab.Platform.Hosting`

#### `ExceptionHandlingExtensions` (classe statique)

**Méthodes**

- `public static IServiceCollection AddLabExceptionHandler<TException, THandler>(this IServiceCollection services)` : Associe un type d'exception à son gestionnaire. Une ligne par type d'exception métier. Activer ensuite le middleware avec `UseLabExceptionHandling`.
- `public static IApplicationBuilder UseLabExceptionHandling(this IApplicationBuilder app)` : Active la gestion des exceptions. À appeler juste après builder.Build().

#### `HostingExtensions` (classe statique)

**Méthodes**

- `public static IHostApplicationBuilder AddLabEnvironment(this IHostApplicationBuilder builder)` : Enregistre `LabEnvironment`. Le nom vient de la clé « Lab:Environment », sinon de l'environnement ASP.NET Core.
- `public static IServiceCollection AddLabHealthChecks(this IServiceCollection services)` : Ajoute les contrôles de santé (voir `MapLabHealthChecks`).
- `public static IEndpointConventionBuilder MapLabHealthChecks(this IEndpointRouteBuilder endpoints, string pattern = "/health")` : Expose les contrôles de santé (par défaut sur /health).
- `public static IServiceCollection AddLabRepositories(this IServiceCollection services)` : Enregistre en Scoped chaque classe « XxxRepository » de l'assembly QUI APPELLE cette méthode, avec son interface « IXxxRepository ». Attention : seules les classes du projet appelant sont trouvées.

#### `ILabExceptionHandler<TException>` (interface)

Transforme une exception métier en réponse d'erreur ProblemDetails.

**Méthodes**

- `ProblemDetails Handle(TException exception)`

#### `LabEnvironment` (record)

Environnement courant de l'application (Development, Recette, Production…).

**Constructeurs**

- `public LabEnvironment(string Name)`

**Propriétés**

- `public string Name { get; init; }`
- `public bool IsProduction { get; }`

