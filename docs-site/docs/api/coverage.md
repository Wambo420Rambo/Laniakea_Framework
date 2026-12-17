---
title: API reference coverage
sidebar_label: Coverage
description: How much of the public API has hand-written XML documentation.
---

# API reference coverage

:::note Source reference
This reference is generated from the repository build, not the [stable NuGet packages](../getting-started/installation.md). When `main` is ahead of the published packages, this reference can include unreleased APIs. Regenerate with `dotnet run --project tools/ApiDocs`; don't edit these pages by hand.
:::

Generated from the XML documentation in the built assemblies by
`dotnet run --project tools/ApiDocs`. Do not edit the generated pages by hand.

| Assembly | Public types | Types with docs | Public members | Direct XML docs | Generated/implicit | Gaps |
|---|---:|---:|---:|---:|---:|---:|
| Laniakea | 106 | 106 | 988 | 931 | 57 | 0 |
| Laniakea.Bridge | 5 | 5 | 40 | 40 | 0 | 0 |

Direct XML docs measures entry presence, not quality or behavioral coverage. Inherited-only entries
may point to the base declaration rather than repeat it. Positional record properties
and primary constructors are synthesized; compiler-generated record members (`Equals`,
`GetHashCode`, `ToString`, `Deconstruct`, `<Clone>$`) and implicit parameterless
constructors are also listed as generated/implicit rather than as gaps.
