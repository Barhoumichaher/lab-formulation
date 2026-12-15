---
name: "lab-startup-di"
description: "À utiliser AVANT de modifier Program.cs ou la configuration de démarrage d'une API, de la WebApp ou d'un batch : enregistrer un service, un repository, le client de l'API Formulation, le cache, la gestion des exceptions, la santé, l'environnement, un middleware ou un endpoint (AddXxx, UseXxx, MapXxx, injection de dépendances). Les paquets Lab.* fournissent déjà ces méthodes ; ce skill indique lesquelles utiliser."
---

# Démarrage des applications : méthodes des paquets Lab.*

La liste complète, générée automatiquement, est dans `references/INJECTION-DEPENDANCES.md`.

## Règle principale

**N'enregistre jamais à la main un service qu'une méthode d'un paquet interne enregistre déjà.**

1. Cherche la méthode dans `references/INJECTION-DEPENDANCES.md` et reprends sa signature exacte.
2. `builder.Services` avant `Build()`, `app` après `Build()`.
3. Cite la méthode et le paquet utilisés.
4. Si aucune méthode ne convient, dis-le avant d'écrire un enregistrement manuel.

Interdits quand une méthode existe : `AddHttpClient<…>` pour le client Formulation, `AddScoped` d'un repository,
`AddExceptionHandler` écrit à la main, `AddHealthChecks()` direct.

## Règles de l'équipe (absentes du code)

| Méthode | Règle |
| --- | --- |
| `ConfigureFormulationClient(configuration, withDelegation)` | `true` : identité de l'utilisateur (WebApp). `false` : compte de service (batchs). L'adresse est dans `Apis:Formulation` de `appsettings.json`. |
| `AddLabRepositories()` | Scanne **le projet qui l'appelle** : une classe `XxxRepository` qui implémente `IXxxRepository` est enregistrée toute seule. Pas de `AddScoped`. Un repository placé dans une autre bibliothèque n'est pas trouvé. |
| `AddLabExceptionHandler<TException, THandler>()` | Une ligne par exception métier, puis `app.UseLabExceptionHandling()` juste après `Build()`. |
| `AddLabHealthChecks()` | Toujours avec `app.MapLabHealthChecks()`. |
| `AddOpenApiDocument(...)` (NSwag) | Dans une API minimale, toujours précédé de `builder.Services.AddEndpointsApiExplorer();`. |

## Program.cs type

```csharp
builder.AddLabEnvironment();
builder.Services.AddLabHealthChecks();
builder.Services.AddLabExceptionHandler<MonException, MonExceptionHandler>();
builder.Services.ConfigureFormulationClient(builder.Configuration, withDelegation: true);

var app = builder.Build();
app.UseLabExceptionHandling();
app.MapLabHealthChecks();
```