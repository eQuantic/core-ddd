# eQuantic Core DDD

**A small, focused set of .NET building blocks for applications built with Domain-Driven Design (DDD) and Clean Architecture.**

These packages were extracted from [`eQuantic/core-api`](https://github.com/eQuantic/core-api) into their own repository so that the DDD / Clean-Architecture layers can evolve and be versioned on their own. They give you the *conventions and tactical building blocks* — aggregate roots and value objects, entity contracts, request/response models, layered exceptions, EF Core model conventions, and a **domain-persistence seam** that maps pure-domain aggregates to storage and dispatches their domain events through an outbox — so your own domain stays pure and your infrastructure stays thin.

| | |
|---|---|
| **Target frameworks** | `net8.0`, `net10.0` (plus `netstandard2.1` for `eQuantic.Core.Exceptions`) |
| **Language** | C# (`latest`, nullable + implicit usings enabled) |
| **License** | [MIT](LICENSE) |
| **Versioning** | [Semantic Versioning](https://semver.org) via `semantic-release` (see [Versioning & releases](#versioning--releases)) |

---

## Table of contents

1. [Why these packages?](#why-these-packages)
2. [The packages at a glance](#the-packages-at-a-glance)
3. [How the layers fit together](#how-the-layers-fit-together)
4. [Installation](#installation)
5. [Package deep-dive](#package-deep-dive)
   - [eQuantic.Core.Domain](#equanticcoredomain)
   - [eQuantic.Core.Application](#equanticcoreapplication)
   - [eQuantic.Core.Exceptions](#equanticcoreexceptions)
   - [eQuantic.Core.Persistence](#equanticcorepersistence)
   - [eQuantic.Core.Persistence.EntityFramework](#equanticcorepersistenceentityframework)
   - [eQuantic.Core.Persistence.Relational](#equanticcorepersistencerelational)
   - [Provider packages: PostgreSQL, MySQL, SQL Server, MongoDB](#provider-packages)
6. [The domain-persistence seam](#the-domain-persistence-seam)
7. [End-to-end walkthrough](#end-to-end-walkthrough)
8. [Versioning & releases](#versioning--releases)
9. [Contributing](#contributing)
10. [License](#license)

---

## Why these packages?

Clean Architecture asks you to keep a strict **dependency direction**: your domain knows nothing about the outside world, your application orchestrates the domain, and infrastructure (databases, HTTP) depends *inward* — never the reverse.

```
Infrastructure  ─────►  Application  ─────►  Domain
 (EF Core, HTTP)         (use cases)         (aggregates, rules)
```

In practice, every service re-implements the same plumbing: an aggregate root that raises domain events, value objects with value equality, a paged-list request that reads `pageIndex`/`filterBy`/`orderBy` from the query string, a set of exceptions that map cleanly to HTTP status codes, and — the hard part — a way to persist a **pure-domain** aggregate without leaking storage concerns into it, while making sure its domain events are never lost.

**eQuantic Core DDD packages that plumbing once, so you don't.** Each package targets one layer, and you only take the ones you need — the domain package has no database dependency, the persistence packages have no HTTP dependency, and the [domain-persistence seam](#the-domain-persistence-seam) keeps your aggregates free of any `IEntity`/DataModel concern.

---

## The packages at a glance

| Package | What it gives you | Key dependencies |
|---|---|---|
| [`eQuantic.Core.Domain`](https://www.nuget.org/packages/eQuantic.Core.Domain) | `AggregateRoot`, `EntityBase`, `ValueObject`, entity contracts, request/result models, query-string filtering & sorting | `eQuantic.Core`, `eQuantic.Linq.Web`, `eQuantic.Core.DomainEvents` |
| [`eQuantic.Core.Application`](https://www.nuget.org/packages/eQuantic.Core.Application) | `IApplicationContext`, an injectable clock, and the request → `QueryOptions` bridge | `eQuantic.Core.Domain`, `eQuantic.Core.Data`, `eQuantic.Mapper`, `eQuantic.Core.CQS.Abstractions` |
| [`eQuantic.Core.Exceptions`](https://www.nuget.org/packages/eQuantic.Core.Exceptions) | A vocabulary of domain exceptions that map to HTTP semantics | — (stand-alone) |
| [`eQuantic.Core.Persistence`](https://www.nuget.org/packages/eQuantic.Core.Persistence) | The **domain-persistence seam** (aggregate repository, tracker, outbox unit of work) over any `eQuantic.Core.Data` repository. No Entity Framework | `eQuantic.Core.Application`, `eQuantic.Core.DataModel` |
| [`eQuantic.Core.Persistence.EntityFramework`](https://www.nuget.org/packages/eQuantic.Core.Persistence.EntityFramework) | EF Core DataModel conventions: audit columns, `HasJsonData` seeding | `eQuantic.Core.Persistence`, `eQuantic.Core.Data.EntityFramework` |
| [`eQuantic.Core.Persistence.Relational`](https://www.nuget.org/packages/eQuantic.Core.Persistence.Relational) | Table naming (pluralize + case), fully-qualified PKs, user-audit foreign keys | `…Persistence.EntityFramework` |
| [`eQuantic.Core.Persistence.PostgreSql`](https://www.nuget.org/packages/eQuantic.Core.Persistence.PostgreSql) | PostgreSQL defaults (snake_case, UTC `CreatedAt` default) | `…Persistence.Relational` |
| [`eQuantic.Core.Persistence.MySql`](https://www.nuget.org/packages/eQuantic.Core.Persistence.MySql) | MySQL defaults (snake_case, UTC `CreatedAt` default) | `…Persistence.Relational` |
| [`eQuantic.Core.Persistence.SqlServer`](https://www.nuget.org/packages/eQuantic.Core.Persistence.SqlServer) | SQL Server defaults (PascalCase, UTC `CreatedAt` default) | `…Persistence.Relational` |
| [`eQuantic.Core.Persistence.MongoDb`](https://www.nuget.org/packages/eQuantic.Core.Persistence.MongoDb) | MongoDB collection/element naming conventions | `…Persistence.EntityFramework` |

> **Two companion packages** complete the picture: **`eQuantic.Core.DomainEvents`** provides the event-raising `AggregateRoot` base, and **`eQuantic.Core.DataModel`** (which lives in [`eQuantic/core-data`](https://github.com/eQuantic/core-data)) owns the `IEntity`/`EntityDataBase` storage contracts and the user-audit interfaces (`IEntityOwned`, `IEntityTrack`, `IEntityHistory`). Your **aggregates** come from `eQuantic.Core.Domain`; your **DataModels** implement `IEntity` from `eQuantic.Core.DataModel`; the seam maps between them.

---

## How the layers fit together

```mermaid
graph TD
    subgraph Domain layer
        D[eQuantic.Core.Domain]
    end
    subgraph Application layer
        A[eQuantic.Core.Application]
    end
    subgraph Infrastructure layer
        P[eQuantic.Core.Persistence]
        EF[eQuantic.Core.Persistence.EntityFramework]
        R[eQuantic.Core.Persistence.Relational]
        PG[eQuantic.Core.Persistence.PostgreSql]
        MY[eQuantic.Core.Persistence.MySql]
        MS[eQuantic.Core.Persistence.SqlServer]
        MG[eQuantic.Core.Persistence.MongoDb]
    end
    X[eQuantic.Core.Exceptions]

    A --> D
    P --> A
    EF --> P
    R --> EF
    PG --> R
    MY --> R
    MS --> R
    MG --> EF

    style D fill:#2d6a4f,color:#fff
    style A fill:#40916c,color:#fff
    style X fill:#9d4edd,color:#fff
```

The arrows are **project references** — and they only ever point *inward* (toward the domain), which is exactly what Clean Architecture requires. `eQuantic.Core.Exceptions` is deliberately stand-alone so any layer can throw its exceptions without dragging in a dependency.

**Domain vs. DataModel.** The defining idea of the 5.x line is that an aggregate is *never* a database row. Your aggregate is a pure-domain object; a separate **DataModel** is what actually gets stored. The seam maps between them and turns domain events into durable outbox messages:

```
Domain aggregate ──map (eQuantic.Mapper)──► DataModel ──► database  ┐
      │                                                             │ one transaction
      └── domain events ──────────────────► outbox rows ───────────┘ ──► relay ──► handlers
```

---

## Installation

Take only what your layer needs. There are two ways to persist aggregates, and they share the same seam.

**Over a native `eQuantic.Core.Data` engine**, with no Entity Framework anywhere in the graph:

```bash
dotnet add package eQuantic.Core.Domain
dotnet add package eQuantic.Core.Exceptions
dotnet add package eQuantic.Core.Persistence
dotnet add package eQuantic.Core.Data.PostgreSql   # or .SqlServer, .MySql, .MongoDb, .CosmosDb, .Cassandra
```

`eQuantic.Core.Persistence` brings `…Application` and `…Domain` with it, and nothing of EF Core.

**Over Entity Framework Core**, with the model conventions of one database:

```bash
dotnet add package eQuantic.Core.Domain
dotnet add package eQuantic.Core.Exceptions
dotnet add package eQuantic.Core.Persistence.PostgreSql
```

Because the persistence packages reference each other transitively, adding `eQuantic.Core.Persistence.PostgreSql` also brings in `…Relational`, `…Persistence.EntityFramework`, `…Persistence`, `…Application` and `…Domain`. Swap the last line for `…MySql`, `…SqlServer` or `…MongoDb` to target a different store.

None of the packages brings an IoC container: they register through `Microsoft.Extensions.DependencyInjection`. If you use Lamar, reference it yourself.

---

## Package deep-dive

### eQuantic.Core.Domain

The heart of the domain layer: the tactical DDD building blocks your model is made of. It references `Microsoft.AspNetCore.App` so the request types can carry MVC/Minimal-API binding attributes, but it has **no database dependency**.

#### Entities — identity equality

`IDomainEntity<TKey>` is the minimal contract (an entity that can surface and set its key). `EntityBase<TKey>` implements it and adds the DDD **identity equality** rule: two entities are equal when they are the same type and share the same non-default `Id`. An entity whose key is still the default value is *transient* and compares only by reference. `EntityBase` is the `int`-keyed shortcut; `EntityDescriptionBase<TKey>` adds a nullable `Description`.

```csharp
using eQuantic.Core.Domain.Entities;

var id = Guid.NewGuid();
Console.WriteLine(new Customer { Id = id } == new Customer { Id = id });   // True  — same identity
Console.WriteLine(new Customer() == new Customer());                       // False — both transient

public sealed class Customer : EntityBase<Guid>;
```

#### Aggregate roots — identity + domain events

`AggregateRoot<TKey>` is the consistency boundary of an aggregate and the source of its domain events. It builds on `eQuantic.Core.DomainEvents.AggregateRoot<TKey>`, so it can `RaiseDomainEvent(...)` and expose the uncommitted ones — and it is **pure domain**: it implements `IDomainEntity<TKey>` and knows nothing about persistence (it is never an `IEntity`/DataModel). `AggregateRoot` (no type argument) is the common `Guid`-keyed case. `Id` has a **protected** setter, so identity is assigned from inside the aggregate.

`eQuantic.Core.DomainEvents` has an `AggregateRoot` of its own, so a file that imports it says which one it means, as the second line does here:

```csharp
using eQuantic.Core.DomainEvents;
using AggregateRoot = eQuantic.Core.Domain.Entities.AggregateRoot;

var order = Order.Place(Guid.NewGuid(), "acme");

foreach (var domainEvent in order.GetUncommittedEvents())   // drained into the outbox on commit (see the seam)
{
    Console.WriteLine(domainEvent.GetType().Name);          // OrderPlaced
}

public sealed class OrderPlaced(Guid orderId) : DomainEventBase
{
    public Guid OrderId { get; } = orderId;
}

public sealed class Order : AggregateRoot          // Guid key
{
    public string Customer { get; private set; } = "";

    private Order(Guid id, string customer)
    {
        Id = id;                                   // protected setter — from inside the aggregate
        Customer = customer;
        RaiseDomainEvent(new OrderPlaced(id));
    }

    public static Order Place(Guid id, string customer) => new(id, customer);
}
```

#### Value objects — value equality

`ValueObject` (namespace `eQuantic.Core.Domain.ValueObjects`) is the base for concepts with **no identity**, compared by the value of their components. Return the defining members from `GetEqualityComponents()` and structural equality, hash code and the `==`/`!=` operators come for free. Value objects are meant to be immutable — expose read-only members and construct a new instance to represent a change.

```csharp
using eQuantic.Core.Domain.ValueObjects;

Console.WriteLine(new Money(10m, "USD") == new Money(10m, "USD"));   // True  — same value
Console.WriteLine(new Money(10m, "USD") == new Money(10m, "EUR"));   // False — a component differs

public sealed class Money(decimal amount, string currency) : ValueObject
{
    public decimal Amount { get; } = amount;
    public string Currency { get; } = currency;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Amount;
        yield return Currency;
    }
}
```

#### Request contracts

A family of request DTOs models the shapes an HTTP API repeatedly needs, pre-decorated with binding attributes (`[FromRoute]`, `[FromQuery]`, `[FromBody]`) so they bind directly in controllers and Minimal APIs.

| Request | Binds | Use for |
|---|---|---|
| `ItemRequest<TKey>` | `Id` from route | "operate on one item by id" |
| `GetRequest<TKey>` | `Id` + `IncludeFields` (query) | reads with optional field expansion |
| `CreateRequest<TBody>` | `Body` from body | create |
| `UpdateRequest<TBody, TKey>` | `Id` (route) + `Body` (body) | update |
| `PagedListRequest<TEntity>` | `pageIndex`, `pageSize`, `filterBy`, `orderBy`, `includeFields` | list endpoints |

Each has a **referenced** variant (`…<…, TReferenceKey>`) implementing `IReferencedRequest<TReferenceKey>`, for nested/sub-resource routes such as `/categories/{categoryId}/products/{id}` — it carries the parent (`categoryId`) key alongside the item key.

#### Query-string filtering & sorting

`PagedListRequest<TEntity>` exposes `FilterBy` and `OrderBy` as typed, bindable collections powered by the [eQuantic.Linq](https://www.nuget.org/packages/eQuantic.Linq) v3 syntax. Clients express filters and ordering in the URL and you get back a typed predicate and typed sorts:

```
GET /v1/products?pageIndex=1&pageSize=20&filterBy=total:gt(100),name:ct(pro)&orderBy=total:desc,name
```

- `filterBy=total:gt(100),name:ct(pro)` → `total > 100 AND name contains "pro"`
- `orderBy=total:desc,name` → order by `total` descending, then `name` ascending

```csharp
using System.Linq.Expressions;
using eQuantic.Linq.Web;   // QuerySort<T>

// request is a PagedListRequest<Product>
Expression<Func<Product, bool>>? predicate = request.GetFilterPredicate();   // null when no filter
IReadOnlyList<QuerySort<Product>> sorts = request.GetSorts();                // empty when none
```

`FilteringCollection<TEntity>` and `SortingCollection<TEntity>` also expose static `TryParse` (for MVC attribute binding) and `BindAsync` (for direct Minimal-API parameters), so they bind natively either way. `PagedListResult<T>` is the counterpart response — items plus paging metadata (`PageIndex`, `PageSize`, `TotalCount`).

A value that is not valid, such as `filterBy=total:nope(100)`, is refused with `400 Bad Request` whichever way the parameter binds: directly, with `[FromQuery]`, or inside a request with `[AsParameters]`. It is never dropped, so it can't pass for a request with no filter. A direct parameter refuses it by throwing `BadHttpRequestException`, which names the key and the value and which ASP.NET Core answers with a 400. An exception handler of your own sees that exception first, so let it keep its `StatusCode`, as [the handler below](#equanticcoreexceptions) does. A direct parameter whose value is absent or empty binds as an empty collection.

---

### eQuantic.Core.Application

Conventions for the application (use-case) layer.

- **`IApplicationContext`** / **`IApplicationContext<TUserKey>`** — an abstraction over "the current runtime": app `Version`, `LocalPath`, `LastUpdate`, plus the current user (`GetCurrentUserIdAsync`, `GetCurrentUserRolesAsync`, `CurrentUserIsInRoleAsync`). Implement it once against your auth stack; your use cases depend on the interface, not on `HttpContext`. The persistence layer reads it to stamp *who* created/updated/deleted a record (see [`UseApplicationAudit`](#the-domain-persistence-seam)).

- **`IDateTimeProviderService`** + **`DateTimeProviderService`** — an **injectable clock** (`GetUtcNow`, `GetLocalNow`, `GetTimestamp`). On `net8.0` it wraps the framework `TimeProvider`; elsewhere it falls back to `DateTimeOffset`. Register it with `services.AddDateTimeProviderService()`. Injecting the clock instead of calling `DateTime.UtcNow` directly makes time deterministic in tests.

- **`PagedListRequestExtensions`** (namespace `eQuantic.Core.Application.Querying`) — bridges the HTTP request model to the native query engine. Because both `PagedListRequest` and `eQuantic.Core.Data` are built on eQuantic.Linq, the filter compiles to the same predicate and the sorts pass straight through:

  ```csharp
  using eQuantic.Core.Application.Querying;
  using eQuantic.Core.Data.Repository;           // PageRequest, PagedResult<T>
  using eQuantic.Core.Data.Repository.Options;   // QueryOptions<T>

  PageRequest page = request.ToPageRequest();                    // pageIndex / pageSize (with defaults)
  QueryOptions<ProductData> options = request.ToQueryOptions();  // filter + sort + includes
  PagedResult<ProductData> result = await readRepository.GetPagedAsync(page, options);
  ```

  A query string names public members and calls methods that only compute, such as `name.toLower()`. A name it may not reach throws `ExpressionSerializationException`, which is a bad request. To allow a method of your own, give the same options to the filter and the sort:

  ```csharp
  using eQuantic.Core.Application.Querying;
  using eQuantic.Core.Data.Repository.Options;
  using eQuantic.Linq.Web;   // QueryStringOptions

  // filterBy=isLate():eq(true)
  var allowed = new QueryStringOptions().AllowMethods(typeof(ProductData), nameof(ProductData.IsLate));
  QueryOptions<ProductData> options = request.ToQueryOptions(allowed);
  ```

- **`IApplicationService`** — a marker interface for application services (useful for assembly-scanning registrations).

---

### eQuantic.Core.Exceptions

A vocabulary of exceptions that carry *domain meaning*, so the edge of your app can translate them into HTTP responses in one place. All are `[Serializable]` and message-localized via resources. This package is stand-alone (`netstandard2.1;net8.0;net10.0`).

| Exception | Meaning | Natural HTTP status |
|---|---|---|
| `EntityNotFoundException` / `EntityNotFoundException<TKey>` | The requested entity does not exist (carries the `Id`) | `404 Not Found` |
| `NoDataFoundException` | A query returned no data for an entity type | `404 Not Found` |
| `InvalidEntityReferenceException<TReferenceKey>` | A referenced parent/related entity is invalid | `400 Bad Request` |
| `InvalidEntityRequestException` | Request validation failed (carries an `Errors` dictionary) | `422 Unprocessable Entity` |
| `ForbiddenAccessException` | The caller may not perform the action | `403 Forbidden` |
| `DependencyNotFoundException` | A required dependency/service was not resolved (carries the `Type`) | `500 Internal Server Error` |

Map them to responses once, e.g. with the ASP.NET Core exception handler:

```csharp
using eQuantic.Core.Exceptions;
using Microsoft.AspNetCore.Diagnostics;

app.UseExceptionHandler(handler => handler.Run(async context =>
{
    var ex = context.Features.Get<IExceptionHandlerFeature>()?.Error;

    var (status, title) = ex switch
    {
        EntityNotFoundException             => (StatusCodes.Status404NotFound,           "Entity not found"),
        NoDataFoundException                => (StatusCodes.Status404NotFound,           "No data found"),
        InvalidEntityReferenceException     => (StatusCodes.Status400BadRequest,         "Invalid reference"),
        InvalidEntityRequestException       => (StatusCodes.Status422UnprocessableEntity,"Validation failed"),
        ForbiddenAccessException            => (StatusCodes.Status403Forbidden,          "Forbidden"),
        DependencyNotFoundException         => (StatusCodes.Status500InternalServerError,"Dependency not found"),
        BadHttpRequestException bad         => (bad.StatusCode,                          "Bad request"),
        _                                   => (StatusCodes.Status500InternalServerError,"Unexpected error"),
    };

    context.Response.StatusCode = status;
    await context.Response.WriteAsJsonAsync(new { status, title, detail = ex?.Message });
}));
```

Throwing from a use case then reads naturally:

```csharp
using eQuantic.Core.Exceptions;

var order = await orders.GetAsync(id) ?? throw new EntityNotFoundException<Guid>(id);
```

---

### eQuantic.Core.Persistence

The [domain-persistence seam](#the-domain-persistence-seam), which has its own section below: the aggregate repository, the tracker, the outbox unit of work and `UseApplicationAudit`. It works over any `eQuantic.Core.Data` repository, the native engines and the Entity Framework family alike, and depends on no Entity Framework itself. A test holds it there, together with `eQuantic.Core.Application`: it fails if EF Core, Humanizer or Lamar reaches their dependencies again.

---

### eQuantic.Core.Persistence.EntityFramework

A set of provider-agnostic **Entity Framework Core conventions** for shaping the tables your **DataModels** map to. Up to 6.x they shipped inside `eQuantic.Core.Persistence`. They keep its namespaces (`eQuantic.Core.Persistence.Extensions`, `eQuantic.Core.Persistence.Options`), so code that calls them reads the same.

Call the convention from `OnModelCreating` and, when auditing is enabled, it configures the audit columns of every entity type based on the interfaces it implements:

```csharp
using eQuantic.Core.Persistence.Extensions;
using Microsoft.EntityFrameworkCore;

protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    base.OnModelCreating(modelBuilder);
    modelBuilder.ApplyDataModelConventions(o => o.EnableEntityAuditing());
}
```

| Implements | Column configured | Nullability |
|---|---|---|
| `IEntityTimeMark` (Domain) | `CreatedAt` | required |
| `IEntityTimeTrack` (Domain) | `UpdatedAt` | nullable |
| `IEntityTimeEnded` (Domain) | `DeletedAt` | nullable |
| `IEntityOwned<…>` (DataModel) | `CreatedById` | required |
| `IEntityTrack<…>` (DataModel) | `UpdatedById` | nullable |
| `IEntityHistory<…>` (DataModel) | `DeletedById` | nullable |

It also ships **`HasJsonData`**, a helper to seed a table from an embedded JSON resource:

```csharp
using eQuantic.Core.Persistence.Extensions;

modelBuilder.Entity<Country>()
    .HasJsonData<Country>("SeedData.countries.json", typeof(MyDbContext).Assembly);
```

---

### eQuantic.Core.Persistence.Relational

Everything in `eQuantic.Core.Persistence.EntityFramework`, **plus relational naming conventions**. Call `ApplyRelationalDataModelConventions` and each entity gets a consistent table name and (optionally) fully-qualified primary-key columns and audit foreign keys:

```csharp
using eQuantic.Core.Persistence.Relational.Extensions;

modelBuilder.ApplyRelationalDataModelConventions(o => o
    .UseSnakeCase()                            // table & key column casing
    .UseFullyQualifiedPrimaryKeys()            // Product.Id → product_id
    .RemoveEntitySuffixFromTableName("Data")   // ProductData → "products"
    .EnableEntityAuditing());
```

What it does for every entity:

- **Table names** are pluralized (via Humanizer) and cased per `NamingCase` — `Product` → `products` (snake) / `Products` (pascal).
- **`RemoveEntitySuffixFromTableName("Data")`** strips a class-name suffix before pluralizing, so `ProductData` maps to `products`.
- **`UseFullyQualifiedPrimaryKeys()`** renames the `Id` column to `{entity}_id` (`product_id`), which many teams prefer for joins.
- **User-audit relationships** — for entities implementing `IEntityOwned<TUser, TUserKey>` / `IEntityTrack<…>` / `IEntityHistory<…>`, it wires the `CreatedBy` / `UpdatedBy` / `DeletedBy` navigations as foreign keys with `DeleteBehavior.NoAction`.

There's also `options.UseDataModelNamingConvention(NamingCase.SnakeCase)` on `DbContextOptionsBuilder` to switch on the matching [EFCore.NamingConventions](https://github.com/efcore/EFCore.NamingConventions) provider so EF's own generated columns are cased consistently too.

---

### Provider packages

Each provider package is a thin layer over the relational conventions that picks **sensible defaults for that database** and sets the right SQL default for `CreatedAt`. You call one method and get an idiomatic schema.

| Package | Default casing | Fully-qualified PKs | `CreatedAt` SQL default | Entry point |
|---|---|---|---|---|
| `…PostgreSql` | snake_case | on | `NOW()`, or `NOW() AT TIME ZONE 'UTC'` on a `timestamp without time zone` column | `ApplyPostgreSqlDataModelConventions()` |
| `…MySql` | snake_case | on | `(UTC_TIMESTAMP())` | `ApplyMySqlDataModelConventions()` |
| `…SqlServer` | PascalCase | on | `GETUTCDATE()` | `ApplySqlServerDataModelConventions()` |
| `…MongoDb` | (as configured) | n/a | n/a | `ApplyMongoDbDataModelConventions()` |

Every default is overridable through the options callback (the same fluent options as the relational layer). The **MongoDB** package is document-oriented: instead of table/PK naming it applies **collection** and **element** naming (`UseSnakeCase()` / `UseCamelCase()` / `UsePascalCase()`, `RemoveEntitySuffixFromCollectionName()`), except to the key of a document, which is always `_id`, still honouring the audit conventions.

The conventions name the table and its key. The other columns take their casing from the naming convention of the context, which the PostgreSQL and MySQL packages switch on with one call:

```csharp
using eQuantic.Core.Persistence.PostgreSql.Extensions;
using Microsoft.EntityFrameworkCore;

protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
    optionsBuilder.UsePostgreSqlDataModelNamingConvention();

protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    base.OnModelCreating(modelBuilder);
    modelBuilder.ApplyPostgreSqlDataModelConventions(o => o.RemoveEntitySuffixFromTableName("Data"));
    // ProductData → products table: snake_case, product_id PK, created_at default = UTC now.
}
```

---

## The domain-persistence seam

This is the piece that lets you keep aggregates **pure** and still persist them reliably. It lives in `eQuantic.Core.Persistence` and is built on the `eQuantic.Core.Data` repository contracts plus `eQuantic.Mapper`, so it runs over a native engine (`eQuantic.Core.Data.PostgreSql` and its siblings) with no Entity Framework at all, or over the `eQuantic.Core.Data.EntityFramework` family.

The three moving parts:

| Type | Role |
|---|---|
| `IAggregateRepository<TAggregate, TData, TKey>` | Loads/stages an **aggregate** by mapping it to/from its **DataModel** (via `eQuantic.Mapper`) and delegating to the native repository. A save writes only the members the aggregate changed since it was loaded. On every write it records the aggregate with the tracker. |
| `IAggregateTracker` | Collects the aggregates mutated in the current unit of work, so their events can be drained on commit. Scoped (one per request). |
| `IDomainUnitOfWork` | On `CommitAsync()`, drains each tracked aggregate's uncommitted domain events, stages them as **outbox** messages, and commits the native unit of work — so the DataModels **and** the outbox rows land in **one transaction**. |

Why the outbox? Because it closes the gap between "saved the aggregate" and "published the event": a crash in between can never lose an event, on any store. Delivery is then the outbox relay's job.

**Register it** — pair `AddDomainPersistence()` with your mappers, the native provider's repositories for your DataModels, and the native outbox:

```csharp
using eQuantic.Core.Persistence.Extensions;

services.AddDomainPersistence();   // IAggregateTracker, IAggregateRepository<,,>, IDomainUnitOfWork
services.AddMappers();             // eQuantic.Mapper — your Order <-> OrderData mappers
// + the native provider repositories for your DataModels, and IOutboxRepository (see the walkthrough)
```

**Define the aggregate (pure domain) and its DataModel (persistence shape)**, with the `OrderPlaced` event from [above](#equanticcoredomain):

```csharp
using eQuantic.Core.Data.Modeling;        // [Entity]
using eQuantic.Core.Data.Repository;      // IEntity<TKey>
using eQuantic.Core.Domain.Entities;      // AggregateRoot, IEntityTimeMark

public sealed class Order : AggregateRoot            // pure domain — raises OrderPlaced
{
    private Order(Guid id, string customer, string status) { Id = id; Customer = customer; Status = status; }

    public string Customer { get; }
    public string Status { get; private set; }

    public static Order Place(Guid id, string customer)
    {
        var order = new Order(id, customer, "placed");
        order.RaiseDomainEvent(new OrderPlaced(id));
        return order;
    }

    // What a stored order comes back through: loading one places nothing, so it raises no event.
    public static Order Restore(Guid id, string customer, string status) => new(id, customer, status);

    public void Ship() => Status = "shipped";
}

[Entity("orders")]
public sealed class OrderData : IEntity<Guid>, IEntityTimeMark   // persistence shape — what actually gets stored
{
    public Guid Id { get; set; }
    public string Customer { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime CreatedAt { get; set; }          // stamped by the engine
    public string? CreatedById { get; set; }         // stamped with UseApplicationAudit(), below
    public Guid GetKey() => Id;
    public void SetKey(Guid key) => Id = key;
}
```

**Map one to the other**, with one class for each direction. `AddMappers()` finds them:

```csharp
using eQuantic.Mapper;

public sealed class OrderToData : IMapper<Order, OrderData>
{
    public OrderData? Map(Order? source) => Map(source, new OrderData());

    public OrderData? Map(Order? source, OrderData? destination)
    {
        if (source is null || destination is null) return null;
        destination.Id = source.Id;
        destination.Customer = source.Customer;
        destination.Status = source.Status;
        return destination;
    }
}

public sealed class DataToOrder : IMapper<OrderData, Order>
{
    public Order? Map(OrderData? source) =>
        source is null ? null : Order.Restore(source.Id, source.Customer, source.Status);

    public Order? Map(OrderData? source, Order? destination) => Map(source);
}
```

**Use it in a command handler** — the aggregate never sees the database, and its event is guaranteed to ship:

```csharp
using eQuantic.Core.Persistence;
using eQuantic.Core.Persistence.Repositories;

public sealed record PlaceOrder(Guid Id, string Customer);

public sealed class PlaceOrderHandler(
    IAggregateRepository<Order, OrderData, Guid> orders,
    IDomainUnitOfWork unitOfWork)
{
    public async Task Handle(PlaceOrder command)
    {
        var order = Order.Place(command.Id, command.Customer);

        await orders.AddAsync(order);      // maps Order → OrderData, tracks the aggregate
        await unitOfWork.CommitAsync();    // writes OrderData AND stages OrderPlaced in the outbox — atomically
    }
}
```

**A save writes what the aggregate changed.** The repository remembers what each aggregate it loads (`GetAsync`) or adds (`AddAsync`) maps to, and `ModifyAsync` writes only the DataModel members whose mapped value changed since, through the native repository's member-scoped `IPartialModifyRepository`. Two requests that load the same row and change different members both keep their change, and a column the aggregate does not carry keeps what the store holds. A save that changed nothing writes nothing, and still drains the aggregate's events.

```csharp
var order = await orders.GetAsync(id);     // remembers what Order maps to
order!.Ship();                             // changes Status only
await orders.ModifyAsync(order);           // UPDATE … SET status = … (and the update's lifecycle stamps)
await unitOfWork.CommitAsync();
```

Values are compared by content: a `JsonNode` or a byte array changed in place counts, a date's kind and an offset's offset count, and a member that cannot be compared counts as changed. Members marked `[Unmapped]` and navigations are never written.

An aggregate the repository did not load or add in its scope, and a native repository without member-scoped writes (the Entity Framework family), still get a whole-row write, which puts back every column as the aggregate maps it. To refuse that instead:

```csharp
using eQuantic.Core.Persistence.Extensions;

services.AddDomainPersistence(options => options.RefuseWholeRowWrites = true);   // ModifyAsync throws InvalidOperationException
```

**Stamp the auditing user.** The native engine already stamps `CreatedAt`/`UpdatedAt`/`DeletedAt` and honours soft delete by convention; `UseApplicationAudit()` fills in *who* by resolving the current user from `IApplicationContext`. The engine takes its conventions from the container, so register them there, next to your implementation of the context:

```csharp
using eQuantic.Core.Application;
using eQuantic.Core.Data.PostgreSql.Extensions;
using eQuantic.Core.Data.Repository;            // DataConventions
using eQuantic.Core.Persistence.Extensions;     // UseApplicationAudit

services.AddPostgreSqlDatabase(connectionString, model => model.Entity<OrderData>(_ => { }));
services.AddSingleton(new DataConventions().UseApplicationAudit());   // CreatedById / UpdatedById / DeletedById
services.AddScoped<IApplicationContext, MyApplicationContext>();
```

---

## End-to-end walkthrough

A PostgreSQL-backed order API, tying the layers together. It runs on the native engine, which targets `net10.0`, and keeps its outbox in the same database with `eQuantic.Core.CQS.Data`:

```bash
dotnet new web -o Orders && cd Orders
dotnet add package eQuantic.Core.Exceptions
dotnet add package eQuantic.Core.Persistence
dotnet add package eQuantic.Core.Data.PostgreSql
dotnet add package eQuantic.Core.CQS
dotnet add package eQuantic.Core.CQS.Data
```

**1. Domain** — the pure `Order` aggregate that raises `OrderPlaced`, and the `PlaceOrderHandler` that saves it, as shown [above](#the-domain-persistence-seam).

**2. Persistence** — the `OrderData` DataModel and its two mappers, also from above, and a migration that creates its table and the outbox's:

```csharp
using eQuantic.Core.CQS.Data.Outbox;      // OutboxDataEntity
using eQuantic.Core.Data.Migration;

[Migration("Create the orders", 2026, 3, 1, 9, 0, 0)]
public sealed class CreateOrders : Migration
{
    public override void Up(IMigrationBuilder migration) => migration
        .For<OrderData>(order => order.EnsureCollection())
        .For<OutboxDataEntity>(message => message.EnsureCollection());
}
```

With Entity Framework, [the provider conventions](#provider-packages) shape the table instead.

**3. Composition root** (`Program.cs`), with the connection string in `ConnectionStrings:Orders`:

```csharp
using eQuantic.Core.Application.Extensions;
using eQuantic.Core.CQS.Data.Extensions;
using eQuantic.Core.CQS.Data.Outbox;
using eQuantic.Core.CQS.Extensions;
using eQuantic.Core.Data.Migration;
using eQuantic.Core.Data.PostgreSql.Extensions;
using eQuantic.Core.Persistence.Extensions;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Orders")!;

builder.Services.AddPostgreSqlDatabase(connectionString, model => model
    .Entity<OrderData>(_ => { })
    .Entity<OutboxDataEntity>(_ => { }));
builder.Services.AddPostgreSqlRepositories();
builder.Services.AddPostgreSqlMigrations(typeof(CreateOrders).Assembly);

builder.Services.AddDomainPersistence();
builder.Services.AddMappers();
builder.Services.AddCQS(options => options.UseCoreDataOutbox());   // IOutboxRepository
builder.Services.AddDateTimeProviderService();
builder.Services.AddScoped<PlaceOrderHandler>();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<IMigrationRunner>().RunAsync();
}
```

**4. Domain errors → HTTP** (`eQuantic.Core.Exceptions`) — wire the exception handler shown [above](#equanticcoreexceptions), then `throw new EntityNotFoundException<Guid>(id)` anywhere and the edge turns it into a `404`. For a query string that names what it may not reach, give its `switch` one more arm: `eQuantic.Linq.Expressions.ExpressionSerializationException => (StatusCodes.Status400BadRequest, "Invalid query")`.

**5. The endpoints**, a write through the handler and a paged, filterable read (`eQuantic.Core.Domain` requests + the `QueryOptions` bridge):

```csharp
using eQuantic.Core.Application.Querying;
using eQuantic.Core.Data.Repository;
using eQuantic.Core.Domain.Entities.Requests;
using eQuantic.Core.Domain.Entities.Results;

app.MapPost("/v1/orders", async (PlaceOrder command, PlaceOrderHandler handler) =>
{
    await handler.Handle(command);
    return Results.Created($"/v1/orders/{command.Id}", command);
});

// GET /v1/orders?pageIndex=1&pageSize=20&filterBy=customer:ct(acme)&orderBy=createdAt:desc
app.MapGet("/v1/orders", async ([AsParameters] PagedListRequest<OrderData> request, IAsyncRepository<OrderData, Guid> reads) =>
{
    var page = await reads.GetPagedAsync(request.ToPageRequest(), request.ToQueryOptions());
    return Results.Ok(new PagedListResult<OrderData>(page.Items, page.PageIndex, page.PageSize, page.TotalCount));
});

app.Run();
```

---

## Versioning & releases

This repository follows [**Semantic Versioning**](https://semver.org) and publishes to NuGet automatically with [`semantic-release`](https://semantic-release.gitbook.io). You never bump a version by hand — the version is computed from commit messages on every push to `main`.

The packages were extracted from `core-api` at its `v4.0.0` release; the tactical DDD building blocks and the domain-persistence seam then shipped as the breaking **`v5.0.0`**. `v6.0.0` moved to `eQuantic.Core.Data` 7.0, `v7.0.0` took Entity Framework out of `eQuantic.Core.Persistence` and Lamar out of `eQuantic.Core.Application`, and `v8.0.0` moved to `eQuantic.Core.Data` 7.9, whose native engines answer a filter as C# does.

### Upgrading to 8.0

No type or method of these packages changed. What a request finds did, on the native engines of `eQuantic.Core.Data` 7.9:

- **A negated filter keeps the rows without a value.** On the relational engines and on Cosmos DB, `filterBy=note:nct(x)`, `note:nin(a|b)` and most uses of `not(…)` left out the rows whose `note` is null. They now come back, and `TotalCount` counts them. A client that does not want them adds `note:neq(null)`.
- **Your own `UpdateManyAsync` and `DeleteManyAsync` by a filter that negates reach those rows too.** Read each one before you upgrade, and add `x.Note != null &&` where it relied on them being skipped.
- **A filter that computes runs in the database.** The relational engines refused `note.length:gte(6)`, `placedAt.year:eq(2026)` or `weight.hasValue:eq(false)` with a `NotSupportedException`, and now run them.
- **Some calls of your own to the repositories ask for `AllowClientEvaluation()`**: `AllAsync`, and a sum, minimum, maximum or average of a computation, when the store can't run them. They used to read the whole filtered table without saying so. The release notes of `eQuantic.Core.Data` [7.8.0](https://github.com/eQuantic/core-data/releases/tag/v7.8.0) and [7.9.0](https://github.com/eQuantic/core-data/releases/tag/v7.9.0) list these and the rest.

Over Entity Framework Core repositories, a filter answers as it did.

### Upgrading to 7.0

- **You call the EF conventions** (`ApplyDataModelConventions`, `HasJsonData`, `DataModelConventionOptions`) **with only `eQuantic.Core.Persistence` referenced**: add `eQuantic.Core.Persistence.EntityFramework`. The namespaces did not change. If you reference a provider package (`…PostgreSql`, `…MySql`, `…SqlServer`, `…MongoDb`, `…Relational`), it brings the new package and nothing changes for you.
- **You used Lamar** (`ServiceRegistry`, `UseLamar`) **through `eQuantic.Core.Application`**: reference `Lamar` yourself.
- **You used Humanizer through `eQuantic.Core.Persistence`**: reference `Humanizer` yourself. The provider packages that name tables with it still bring it.

| Commit type | Example | Resulting bump |
|---|---|---|
| `fix:` / `perf:` | `🐛 fix: correct paging offset` | patch (`5.0.0` → `5.0.1`) |
| `feat:` | `✨ feat: add slug filtering` | minor (`5.0.0` → `5.1.0`) |
| `feat!:` / `BREAKING CHANGE:` | `✨ feat!: rename aggregate contract` | major (`5.0.0` → `6.0.0`) |
| `docs:` / `chore:` / `refactor:` / `test:` / `ci:` | `📝 docs: expand README` | none (no release) |

When a release fires, the pipeline (`.github/workflows/release.yml`) runs the test matrix, then `semantic-release` computes the version, updates `CHANGELOG.md` + `src/Directory.Build.props`, packs all `src/**` projects, pushes the `.nupkg` + `.snupkg` symbols to NuGet.org, and creates the `v{version}` git tag and GitHub release.

Commits use the `emoji type: description` house style (the leading gitmoji is optional to the analyzer):

```
✨ feat: add the aggregate repository seam
🐛 fix: correct paging offset in list endpoint
📝 docs: document the domain-persistence seam
♻️ refactor: simplify request binding
✅ test: cover the outbox unit of work
🔧 chore: bump EF Core to 10.0.3
```

---

## Contributing

1. Branch off `main`.
2. Build and test both target frameworks:
   ```bash
   dotnet test eQuantic.Core.DDD.sln -c Release
   ```
3. Commit using the [conventional format](#versioning--releases) above — the commit type is what drives the released version.
4. Open a pull request against `main`. CI (`.github/workflows/ci.yml`) builds and tests on Linux and Windows and smoke-packs the packages.

---

## License

Released under the [MIT License](LICENSE). © eQuantic Tech.
