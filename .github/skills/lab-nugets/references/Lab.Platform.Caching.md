# Lab.Platform.Caching 1.0.0

<!-- Fichier généré par tools/NugetCatalog. Ne pas modifier à la main : relancer le générateur. -->

> Cache distribué : lire une valeur ou la calculer et la stocker.

- **Installation** : `<PackageReference Include="Lab.Platform.Caching" Version="1.0.0" />`
- **Framework requis** : `Microsoft.AspNetCore.App`
- **Framework cible lu** : `net10.0`
- **Espaces de noms** : `Lab.Platform.Caching`

## Référence de l'API publique

### Espace de noms `Lab.Platform.Caching`

#### `CachingExtensions` (classe statique)

**Méthodes**

- `public static IServiceCollection AddLabDistributedCache(this IServiceCollection services)` : Enregistre `ILabCache` (cache en mémoire dans cette version).

#### `ILabCache` (interface)

Cache partagé par toutes les API de la plateforme.

**Méthodes**

- `Task<T> GetOrSetAsync<T>(string key, Func<CancellationToken, Task<T>> factory, TimeSpan duration, CancellationToken cancellationToken = default)` : Renvoie la valeur en cache, ou l'obtient avec `factory` et la stocke.

