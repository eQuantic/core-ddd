# Changelog

## [8.0.0](https://github.com/eQuantic/core-ddd/compare/v7.6.0...v8.0.0) (2026-12-30)

### ⚠ BREAKING CHANGES

* on the native engines, a filter that negates (nct, nin, not) also returns the rows whose member is null, and an update or a delete by one reaches them. Add note:neq(null) to the filter where they are not wanted. AllAsync and an aggregate that the store cannot compute throw until AllowClientEvaluation() is added.

### Features

* move to eQuantic.Core.Data 7.9.0 ([#23](https://github.com/eQuantic/core-ddd/issues/23)) ([af95420](https://github.com/eQuantic/core-ddd/commit/af95420c6b0e827188bf513eda94b621bbf656c2))

## [7.6.0](https://github.com/eQuantic/core-ddd/compare/v7.5.2...v7.6.0) (2026-12-25)

### Features

* refuse an invalid filterBy or orderBy that a Minimal API binds directly ([#21](https://github.com/eQuantic/core-ddd/issues/21)) ([43017f5](https://github.com/eQuantic/core-ddd/commit/43017f5a4f2f8fb19ac1e2444087545e1bf36254))

## [7.5.2](https://github.com/eQuantic/core-ddd/compare/v7.5.1...v7.5.2) (2026-12-25)

### Bug Fixes

* **deps:** move to eQuantic.Core.Data 7.7.2 ([#22](https://github.com/eQuantic/core-ddd/issues/22)) ([42c6dda](https://github.com/eQuantic/core-ddd/commit/42c6dda199a1d1f20bb60b3a05482861f4c68c74))

## [7.5.1](https://github.com/eQuantic/core-ddd/compare/v7.5.0...v7.5.1) (2026-12-25)

### Bug Fixes

* stamp CreatedAt with the right instant whatever the time zone of the PostgreSQL session ([#19](https://github.com/eQuantic/core-ddd/issues/19)) ([620bcf6](https://github.com/eQuantic/core-ddd/commit/620bcf678a390910f19320b822f4e218f65b9b8c))

## [7.5.0](https://github.com/eQuantic/core-ddd/compare/v7.4.0...v7.5.0) (2026-12-25)

### Features

* move to eQuantic.Core.Data 7.7 and give the sort the options of the query string ([#17](https://github.com/eQuantic/core-ddd/issues/17)) ([db49904](https://github.com/eQuantic/core-ddd/commit/db499045ddc30b751899ad914684982abae57a76))

## [7.4.0](https://github.com/eQuantic/core-ddd/compare/v7.3.0...v7.4.0) (2026-12-22)

### Features

* move to eQuantic.Core.Data 7.6 and fix the MySQL and MongoDB conventions ([#16](https://github.com/eQuantic/core-ddd/issues/16)) ([2c4d0c7](https://github.com/eQuantic/core-ddd/commit/2c4d0c7d74b485ae5ac9f69907f327d49527c414))

## [7.3.0](https://github.com/eQuantic/core-ddd/compare/v7.2.1...v7.3.0) (2026-12-09)

### Features

* move to eQuantic.Core.Data 7.2 and the Entity Framework family on it ([#15](https://github.com/eQuantic/core-ddd/issues/15)) ([29f83da](https://github.com/eQuantic/core-ddd/commit/29f83da24e8857333a9800a57646143843c130f6)), closes [#14](https://github.com/eQuantic/core-ddd/issues/14)

## [7.2.1](https://github.com/eQuantic/core-ddd/compare/v7.2.0...v7.2.1) (2026-11-18)

### Bug Fixes

* **deps:** move to eQuantic.Core.Data 7.1.1 ([#13](https://github.com/eQuantic/core-ddd/issues/13)) ([2a1c5a1](https://github.com/eQuantic/core-ddd/commit/2a1c5a18761819ae178b900a2e419c68cfe8094f)), closes [#12](https://github.com/eQuantic/core-ddd/issues/12)

## [7.2.0](https://github.com/eQuantic/core-ddd/compare/v7.1.1...v7.2.0) (2026-11-18)

### Features

* an aggregate saves the members it changed, never its whole row ([#11](https://github.com/eQuantic/core-ddd/issues/11)) ([0cd1570](https://github.com/eQuantic/core-ddd/commit/0cd1570653c143603cdbaea6829a79e235427ff3)), closes [#10](https://github.com/eQuantic/core-ddd/issues/10)

## [7.1.1](https://github.com/eQuantic/core-ddd/compare/v7.1.0...v7.1.1) (2026-11-15)

### Bug Fixes

* **deps:** the Entity Framework family without known vulnerabilities ([#9](https://github.com/eQuantic/core-ddd/issues/9)) ([ad1ee75](https://github.com/eQuantic/core-ddd/commit/ad1ee758a623935729f9c64a857ff2edf3ef8d37)), closes [#8](https://github.com/eQuantic/core-ddd/issues/8)

## [7.1.0](https://github.com/eQuantic/core-ddd/compare/v7.0.0...v7.1.0) (2026-11-15)

### Features

* move to eQuantic.Core.Data 7.1 and the Entity Framework family on it ([#7](https://github.com/eQuantic/core-ddd/issues/7)) ([78572f0](https://github.com/eQuantic/core-ddd/commit/78572f0f4f5e4ed10a81141598cd8ac34d5a94e1)), closes [#6](https://github.com/eQuantic/core-ddd/issues/6)

## [7.0.0](https://github.com/eQuantic/core-ddd/compare/v6.0.0...v7.0.0) (2026-11-14)

### ⚠ BREAKING CHANGES

* a project that calls ApplyDataModelConventions, HasJsonData or DataModelConventionOptions with only eQuantic.Core.Persistence referenced now needs eQuantic.Core.Persistence.EntityFramework (a provider package brings it). A project that used Lamar through eQuantic.Core.Application, or Humanizer through eQuantic.Core.Persistence, references it itself.

### Features

* the aggregate seam without Entity Framework, and Application without Lamar ([#5](https://github.com/eQuantic/core-ddd/issues/5)) ([1c2b88a](https://github.com/eQuantic/core-ddd/commit/1c2b88a84cfb5025d2443479c7c4cd575ace89da))

## [6.0.0](https://github.com/eQuantic/core-ddd/compare/v5.0.1...v6.0.0) (2026-11-14)

### ⚠ BREAKING CHANGES

* core-ddd now depends on eQuantic.Core.Data 7.0, whose repositories change what some existing calls do (a duplicate key surfaces as DuplicateKeyException at commit, among others). Applications get that behaviour through core-ddd, and must reference the 7.0 line of eQuantic.Core.Data and its EF family.

### Features

* move to eQuantic.Core.Data 7.0 and publish through trusted publishing ([#3](https://github.com/eQuantic/core-ddd/issues/3)) ([9d05ae6](https://github.com/eQuantic/core-ddd/commit/9d05ae6d04663141ece0c45131f0353289c85eb8))

## [5.0.1](https://github.com/eQuantic/core-ddd/compare/v5.0.0...v5.0.1) (2026-07-25)

### Bug Fixes

* resolve build warnings and refresh the README for v5.0.0 ([31e5451](https://github.com/eQuantic/core-ddd/commit/31e5451f34ff0ea08afca9b989a85692bbcfd24c))

## [5.0.0](https://github.com/eQuantic/core-ddd/compare/v4.0.0...v5.0.0) (2026-07-24)

### ⚠ BREAKING CHANGES

* EntityBase<TKey> now compares by identity instead of by reference, so
sets, dictionaries and Distinct() treat two instances with the same key as one entity.

### Features

* tactical DDD blocks and the domain-persistence seam ([d28be9f](https://github.com/eQuantic/core-ddd/commit/d28be9f17f9d7aa7b0723f7677e7aa35cdd2abed))

### Bug Fixes

* **build:** drop the sibling-repo project from the solution ([7184d84](https://github.com/eQuantic/core-ddd/commit/7184d841168ebc80685e7b1844adf212bbde99a2))
