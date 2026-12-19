# DomainDrivenDesign improvement plan

Created 2026-12-19 against commit `569858b` on `main`. Nothing in this plan has been implemented yet.

This document is a handover. It holds the findings of a review of this repository, the decisions the owner has made, and the work split into tasks. Each task is one pull request.

## 1. How to use this plan

1. Read sections 2 to 5 once. They give the baseline, the decisions and the rules that apply to every task.
2. Take the first task in section 6 whose status is `todo` and whose dependencies are `done`. Do not start a task early and do not combine tasks.
3. Read the task in section 7 and every finding it cites in section 8.
4. If the task lists owner input, get it before writing code. Section 4 has the open decisions, each with a recommendation.
5. Before you change anything, build and test `main` and note the warnings and the test counts. That is your baseline.
6. Do the work as one pull request against `main`. Update the task's status in section 6 in the same pull request.
7. If the code or the latest versions no longer match what is written here, trust what you find, say so in the pull request, and correct this document.

The work has four phases:

| Phase | What it delivers | Tasks |
| --- | --- | --- |
| 0. Foundation | .NET 11, current packages, real tests, accurate docs | PR-01 to PR-06 |
| 1. Fixes | Defects fixed without changing public contracts | PR-07 to PR-11 |
| 2. Telemetry | OpenTelemetry-compatible traces and metrics | PR-12 to PR-14 |
| 3. Breaking release | Reliable delivery, a cleaner contract and package layout | PR-15 to PR-26 |

Section 7 ends with a backlog of smaller items that are not sequenced.

How far to trust this document: statements marked "reproduced" or "tried" were run on 2026-12-19, and the appendices list them. Everything else was read from the code and not run. Nothing was run against a real database or broker.

## 2. Baseline on 2026-12-19

### What the library is

A set of NuGet packages for services whose aggregates raise domain events. An application defines aggregates and events; the library stores each aggregate as JSON in SQL Server, records its new events in a table in the same transaction, and publishes them to RabbitMQ.

How a dispatch works today:

1. An aggregate calls `AddEvent`, which gives each event the next sequence number and a timestamp and adds it to `UncommittedEvents`.
2. `IAggregateDispatcher.Dispatch` serializes the aggregate and its events.
3. One SQL transaction upserts the row in `AggregateStore` and inserts the events into `UnpublishedEventStore`.
4. After the commit, each event is published to the topic exchange `{BoundedContext}.{AggregateType}` with the event type as routing key.
5. A subscriber declares the quorum queue `{BoundedContext}.{AggregateType}.{EventType}`, resolves every `IMessageHandler<TEvent>` and acknowledges the message.

The application has to call `IDomainEventPublisher.Connect` once before the first dispatch (FUN-02).

Configuration keys: `SqlDatabase:ConnectionString`, and the section `RabbitMq` with `Nodes` (each `Host` and `Port`), `Username`, `Password`, `VirtualHost` and `BoundedContext`.

### Projects

| Project | Package id | Content |
| --- | --- | --- |
| `src/Domain.Abstractions` | `DomainDrivenDesign.Domain.Abstractions` | `AggregateRoot<TId>`, `IDomainEvent`, value objects, `IAggregateDispatcher`, `IAggregateReader` |
| `src/Domain` | `DomainDrivenDesign.Domain` | `AggregateDispatcher`, `AggregateReader` (both internal) |
| `src/Domain.DependencyInjection` | `DomainDrivenDesign.Domain.DependecyInjection` (sic) | `AddDomain` |
| `src/Domain.Persistence.Abstractions` | `DomainDrivenDesign.Domain.Persistence.Abstractions` | `IAggregateUnitOfWork`, `IAggregateStoreReadRepository`, records |
| `src/Domain.Persistence.MsSql` | `DomainDrivenDesign.Domain.Persistence.MsSql` | SQL Server implementation on ADO.NET |
| `src/Domain.Persistence.MsSql.DbUp` | `DomainDrivenDesign.Domain.Persistence.MsSql.DbUp` | Schema script and `WithDomainPersistence()` |
| `src/Domain.Persistence.DependencyInjection` | `DomainDrivenDesign.Domain.Persistence.DependencyInjection` | `AddSqlPersistence` |
| `src/Domain.Messaging.Abstractions` | `DomainDrivenDesign.Domain.Messaging.Abstractions` | `IDomainEventPublisher`, `IDomainEventSubscriber`, `Envelope<T>` |
| `src/Domain.Messaging.RabbitMq` | `DomainDrivenDesign.Domain.Messaging.RabbitMq` | Publisher, subscriber, connection provider, settings, `IMessageHandler<T>` |
| `src/Domain.Messaging.DependencyInjection` | `DomainDrivenDesign.Domain.Messaging.DependencyInjection` | `AddRabbitMq` |
| `tests/Domain.Messaging.IntegrationTests` | not packed | One placeholder test, no project references |

All ten packages share the version in `Directory.Build.props`, currently `0.1.6-dev`.

### State of the repository

- `main` is at `569858b` locally and on GitHub, 27 commits. The GitHub repository is public. It has no pull requests, issues, releases, workflows or branch protection.
- `dotnet build DomainDriverDesign.sln` gives 0 errors. A clean checkout has 7 warnings, all CS8618: `AggregateId`, `AggregateType` and `LatestSequence` (twice) in `AggregateRoot.cs`, and `_transaction` in three files of `Domain.Persistence.MsSql`. The checkout on the owner's machine has an eighth, CA1050 for `IAggregateStoreReadRepository`, because a `.editorconfig` in the owner's home directory applies to it (STR-06).
- `dotnet test DomainDriverDesign.sln` passes its single placeholder test.
- `dotnet format DomainDriverDesign.sln --verify-no-changes` reports nothing in a clean checkout. On the owner's machine it exits with code 2: `CHARSET` for `IMessageHandler.cs` and `DbUpExtensions.cs`, which start with a byte-order mark, and the CA1050 warning.
- All tracked text files use LF line endings. There is no `.editorconfig`, `global.json` or `Directory.Packages.props`. `nuget.config` lists no sources, so the sources of the user's own NuGet configuration apply.

### Toolchain

- .NET SDK 11.0.101 was installed on the owner's development machine (macOS, Apple Silicon) on 2026-12-19, next to 8.0.204 and 8.0.416. The .NET 11.0.1 and ASP.NET Core 11.0.1 runtimes came with it. There is no `global.json`, so 11.0.101 is the SDK in use.
- All projects still target `net8.0`. .NET 8 reached end of support on 2026-11-10. .NET 11.0.1 is the latest release; .NET 11 and .NET 10 are both supported until 2028-11-14.
- The Docker client is installed. The Docker daemon was not reachable when checked, so start it before the integration tasks.

### Consumers

Two applications owned by the repository owner use these packages. Both target `net8.0`.

- **Consumer A** has not changed since March 2025. It pins `0.1.1-dev` of the three registration packages and of the DbUp package. It uses `AddDomain`, `IAggregateDispatcher`, `IAggregateReader`, `IMessageHandler<T>`, `IDomainEventSubscriber` and `WithDomainPersistence()`. Version `0.1.1-dev` predates the messaging rewrite of January 2026 (`9a2efe9`), so moving it to any current version is a migration of its own (Appendix C).
- **Consumer B** is the active one. It references `DomainDrivenDesign.Domain.DependecyInjection` at `0.1.6-dev`, the current version, and the DbUp package at `0.1.5-dev`. Its API host and its worker both call `IDomainEventPublisher.Connect` at startup. The worker subscribes to four event types. The aggregate raises a fifth event type that nothing subscribes to (D7).

Both register their handlers as transient through assembly scanning, pass the class name as the aggregate type, declare event types with `nameof`, and pass their host's stopping token to `Subscribe`.

### Package feed

Packages are published to the owner's GitHub Packages feed. On nuget.org, three ids of this family are taken by packages that were not built from this repository: `DomainDrivenDesign.Domain` (1.0.0 to 1.0.3, a `net7.0` package), `DomainDrivenDesign` and `DomainDrivenDesign.Core`. The other nine package ids of this repository do not exist on nuget.org (checked 2026-12-19).

## 3. Decisions made

| Decision | Source |
| --- | --- |
| Target `net11.0` only | Owner, explicit |
| Update the stack and all packages to the latest versions | Owner, explicit |
| Add OpenTelemetry support. Read as instrumentation: traces, metrics and trace context carried across the broker, built on `ActivitySource` and `Meter` | Owner asked for OpenTelemetry; this reading was presented and not objected to |
| Split the work into tasks, one pull request each | Owner, explicit |
| Order: foundation, then fixes that keep contracts, then telemetry, then one breaking release | Proposed, not objected to |
| Keep DbUp.Reboot for now | Proposed, not objected to; D13 revisits it |

## 4. Open decisions for the owner

Ask the owner when the first task that needs the answer comes up. A recommendation is not an approval.

| Id | Question | Recommendation | Needed by |
| --- | --- | --- | --- |
| D1 | `AGENTS.md` has no `Conventions:` line. Should the repository adopt the owner's team conventions, so that agents apply them and the reviewer agent reviews each pull request? | Decide before PR-02, because it changes what the agent instructions should say | PR-02 |
| D2 | Which test libraries? `coding-style.md` names FluentAssertions, Moq and Bogus, but none is referenced | Plain xUnit asserts and hand-written fakes, so no new packages. FluentAssertions 8 and later needs a paid licence for commercial use; check before adopting it | PR-03 |
| D3 | How do tests get their infrastructure? (a) SQL Server and RabbitMQ for integration tests. (b) A dependency injection container, logging and in-memory configuration, which the base framework does not contain | (a) Testcontainers (`Testcontainers.MsSql`, `Testcontainers.RabbitMq`). These are new test-only packages and need Docker running. (b) `<FrameworkReference Include="Microsoft.AspNetCore.App" />` in the test project. It adds no package and was tried (Appendix A). The alternative is three more test-only packages | PR-04 |
| D4 | Add a CI workflow, and publish packages from it? `AGENTS.md` forbids touching CI files without an explicit request | Yes to both, after PR-03. Publish only from a version tag, so that every published version maps to a commit (STR-07) | PR-06 |
| D5 | Versioning: which version follows `0.1.6-dev`, and when are packages published? | Publish nothing until Phase 1 is merged, then `0.2.0-dev`; Phase 3 ends in `1.0.0` or higher | Before anything is published; PR-26 at the latest |
| D6 | What is the key of an aggregate type: the class name, or a declared name? | The class name, enforced on write (PR-08). Both consumers already pass the class name | PR-08 |
| D7 | What happens when an event is published and no queue is bound? Today the publish throws after the commit, and Consumer B raises an event type that it does not subscribe to | Publish without the `mandatory` flag, so that a missing subscriber is not an error for the publisher | PR-10 |
| D8 | Telemetry names, whether the aggregate id may be a span tag, and whether to ship a registration package that depends on `OpenTelemetry.Api` | Sources and meters named `DomainDrivenDesign.Domain` and `DomainDrivenDesign.Domain.Messaging`; aggregate id on spans only; decide on the extra package at PR-14 | PR-12 |
| D9 | Naming scheme for assemblies, namespaces and package ids | Assembly name and root namespace equal the package id. Choose ids that are free on nuget.org; three of this family are taken (section 2). A prefix of the owner's own is the safest choice | PR-15 |
| D10 | Message contract v2: serializer, envelope fields, and whether every domain event is published or only marked ones | System.Text.Json on both sides; fields listed in PR-17; publish only events that opt in | PR-17 |
| D11 | Queue layout and failure policy | One queue per subscriber and aggregate type; requeue up to a delivery limit, then dead-letter | PR-22 |
| D12 | Stored state: keep serializing the aggregate itself, or persist an explicit state object? | Keep it for now, add a schema version column and an upgrade hook | PR-25 |
| D13 | Stay on DbUp.Reboot (no release since July 2024) or move to mainstream DbUp (`dbup-sqlserver` 7.2.0)? Moving changes the builder type that consumers pass to `WithDomainPersistence()` | Move in Phase 3, together with the other breaking changes, and check first that the journal of executed scripts carries over | Backlog |
| D14 | Code coverage under Microsoft.Testing.Platform. `coverlet.collector` is a VSTest collector | Leave coverage out until CI exists, then choose | PR-06 |
| D15 | The repository has no `.editorconfig`, so the build and the formatter follow whatever `.editorconfig` lies above the checkout. Add one with `root = true`? | Yes, in PR-01. Copy the general and C# sections of the file in the owner's home directory, except its CA1050 line, which waits for PR-15. Settle the line length first: `coding-style.md` says about 120 characters, that file says 200 | PR-01 |
| D16 | `coding-style.md` says a log message must not end with a period. All 34 message templates in the code end with one. Which one wins? | The style guide: write new messages without the period and change the old ones in PR-15 | The first task that adds a log message |

## 5. Rules for every pull request

**Repository rules.** From `AGENTS.md` and `ai-instructions/coding-style.md`:

- Do not add a NuGet package without the owner's explicit approval.
- Do not change CI/CD files unless the owner asks.
- Keep secrets, tokens and personal data out of code, configuration, logs and telemetry.
- New and changed code follows `ai-instructions/coding-style.md`. The rules that matter most here: file-scoped namespaces; primary constructors; `sealed` unless inheritance is intended; `is null` and `is not null`; a `CancellationToken` on async methods; `TimeProvider` instead of the system clock; no `Async` suffix without a synchronous overload; no `ConfigureAwait(false)`; exception messages end with a period. Existing code breaks several of these (STR-10). Do not restyle lines your task does not touch; PR-15 does that.
- `AGENTS.md` has no `Conventions:` line. An agent that applies team conventions only to adopting repositories must treat this one as out of scope and follow the repository's own documents. A reviewer agent that declines such repositories will not review these pull requests (D1).

**Ask the owner before** changing a shipped public API, a message, schema or configuration contract, an acknowledge or retry policy, a package or framework version, or project references, unless section 3 or the task records the approval. Name the approval in the pull request.

**Baseline first.** Build and test `main` before you change anything, and note the warning codes and the test counts. Compare against that, not against the numbers in section 2: they depend on the machine.

**Tests first.** For a fix or new behaviour, write the test, run it and see it fail for the reason the task describes. Then change production code. A build error or zero tests run does not count as a failing test. A refactoring has no failing test: name the tests that cover it and run them before and after.

**Checks.** Run each as its own command and read the test counts.

```
dotnet build DomainDriverDesign.sln
dotnet test DomainDriverDesign.sln                                     # until PR-01 is merged
dotnet test --solution DomainDriverDesign.sln                          # from PR-01 on
dotnet test --project tests/Domain.UnitTests/Domain.UnitTests.csproj   # one project, from PR-03 on
dotnet format DomainDriverDesign.sln --include <files>                 # then again with --verify-no-changes
dotnet list DomainDriverDesign.sln package --vulnerable --include-transitive
```

**Tool behaviour found in the trial.**

- `dotnet sln DomainDriverDesign.sln add <project>` fails with SDK 11.0.101. It prints that the project was added, then "Solution folder 'src' already contains a project with the filename 'Domain.csproj'", exits with code 1 and leaves the file unchanged. Add `--include-references false`. The command then adds the project under its solution folder and rewrites the file: it adds `x64` and `x86` platforms for every project and moves the `SolutionProperties` section. Accept that once, or edit the file by hand.
- Until the repository has its own `.editorconfig` (D15), the build and `dotnet format` follow any `.editorconfig` above the checkout. Section 2 shows the difference on the owner's machine.
- The base framework has no dependency injection container, no `AddLogging` and no in-memory configuration. A test that needs them gets them as D3 decides. If it needs no database and no broker, keep it apart from the tests that start Docker containers, so that it runs without Docker.

**Migration scripts.** DbUp records each executed script by its embedded resource name, today `Domain.Persistence.MsSql.DbUp.Scripts.0001_CreateDomainPersistence.sql`, and does not run a recorded script again.

- Never change the content or the resource name of a script that has shipped. FUN-21 shows what happens when one is edited.
- A schema change is a new numbered script next to `0001_CreateDomainPersistence.sql`.
- Write every new script so that running it twice does no harm.

**A pull request is done when:**

- It contains only its task. Unrelated findings go into this plan, not into the diff.
- Build and tests pass, and the build has no warning that the baseline did not have, unless the task says so.
- The formatter was run on the touched files, then verified.
- Documents that the change makes wrong are updated in the same pull request.
- No test was deleted, skipped or weakened. A test that pins behaviour which the task changes on purpose is updated, and the pull request says so.
- Its description says what changed, which findings it closes, which checks ran with their results, what did not run, and which approvals it relies on.
- Section 6 of this plan shows the new status.

Creating branches, commits and pull requests follows the rules of the agent doing the work. If it needs the owner's approval to commit or push, it asks.

## 6. Task overview

Status values: `todo`, `in progress`, `done`, `blocked`. Sizes: S is under about 100 changed lines, M up to about 400, L more.

| Task | Title | Phase | Depends on | Breaks consumers | Owner input | Size | Status |
| --- | --- | --- | --- | --- | --- | --- | --- |
| PR-01 | Retarget to .NET 11 and move the tests to xunit.v3 | 0 | none | Yes, needs .NET 11 | Confirm `global.json`, D15 | S | todo |
| PR-02 | Make the docs and agent instructions describe this repository | 0 | PR-01 | No | D1, D2 | M | todo |
| PR-03 | Unit test foundation | 0 | PR-01 | No | D2 | M | todo |
| PR-04 | Integration test harness for SQL Server and RabbitMQ | 0 | PR-03 | No | D3 | M | todo |
| PR-05 | Update runtime packages, central package management | 0 | PR-01, ideally PR-04 | Possibly | Central versions, pin, source | S | todo |
| PR-06 | Continuous integration | 0 | PR-03 | No | D4, D14 | S | todo |
| PR-07 | Unit of work: real errors, reusable, null-safe sequence | 1 | PR-03, PR-04 | No, adds a schema script | The new script | M | todo |
| PR-08 | Dispatcher: clear events, save without events, one key | 1 | PR-03 | Behaviour | D6 | M | todo |
| PR-09 | Connection provider and RabbitMQ settings validation | 1 | PR-04, PR-05 | Behaviour | none | M | todo |
| PR-10 | Publisher: connect on demand, time out, declare once | 1 | PR-09 | Behaviour | D7 | L | todo |
| PR-11 | Subscriber: scope per message, recovery, token semantics | 1 | PR-09 | Behaviour | Token change | M | todo |
| PR-12 | Telemetry in the core: dispatch and read | 2 | PR-08 | No | D8 | M | todo |
| PR-13 | Telemetry in messaging: publish, process, trace propagation | 2 | PR-10, PR-11, PR-12 | No, adds headers | D8 | M | todo |
| PR-14 | Optional package for OpenTelemetry registration | 2 | PR-13 | No | D8 | S | todo |
| PR-15 | Renames, type moves and style clean-up | 3 | PR-13 | Yes | D9, D16 | L | todo |
| PR-16 | Aggregate API: encapsulation, cancellation, clock | 3 | PR-15 | Yes | Design | L | todo |
| PR-17 | Message contract v2 | 3 | PR-16 | Yes | D10 | L | todo |
| PR-18 | Outbox, part 1: store publishable messages | 3 | PR-17 | Schema | Design | M | todo |
| PR-19 | Outbox, part 2: relay | 3 | PR-18 | Yes | Design | L | todo |
| PR-20 | Outbox, part 3: retention | 3 | PR-19 | No | none | S | todo |
| PR-21 | Optimistic concurrency | 3 | PR-16 | Yes | Design | M | todo |
| PR-22 | Consumer topology v2, retry and dead-lettering | 3 | PR-17 | Yes | D11 | L | todo |
| PR-23 | Registration builder, startup service, package layout | 3 | PR-19, PR-22 | Yes | Design | L | todo |
| PR-24 | Idempotent consumers | 3 | PR-21, PR-22 | Schema | Design | L | todo |
| PR-25 | Stored state: serializer and versioning | 3 | PR-16 | Yes | D12 | M | todo |
| PR-26 | Release | 3 | All of Phase 3 that is planned | n/a | D5 | S | todo |

## 7. Tasks

### Phase 0: foundation

#### PR-01: Retarget to .NET 11 and move the tests to xunit.v3

**Goal.** Every project targets `net11.0`, the SDK and the test runner are pinned, and the build shows no new warnings.

**Findings.** STR-09, STR-06, STR-05. Steps 1 to 4 were applied to a throwaway copy, built and tested (Appendix A).

**Changes.**

1. Add `global.json`. The `test` entry is required: with xunit.v3 on SDK 10 or later, `dotnet test` otherwise fails with "Testing with VSTest target is no longer supported by Microsoft.Testing.Platform".

   ```json
   {
     "sdk": { "version": "11.0.101", "rollForward": "latestFeature" },
     "test": { "runner": "Microsoft.Testing.Platform" }
   }
   ```

2. Set `TargetFramework` to `net11.0` in all eleven projects. Move `TargetFramework`, `ImplicitUsings`, `Nullable`, `Authors`, `PackageLicenseExpression` and `RepositoryUrl` into `Directory.Build.props`, so that the next retarget is one line.
3. Remove the nine package references that .NET 11 makes redundant. The base framework now contains these assemblies, and NuGet warns with NU1510 when they are referenced:

   | Project | Remove |
   | --- | --- |
   | `Domain` | `Microsoft.Extensions.Logging.Abstractions` |
   | `Domain.Messaging.Abstractions` | `Microsoft.Extensions.Configuration.Abstractions`, `Microsoft.Extensions.DependencyInjection.Abstractions` |
   | `Domain.Messaging.DependencyInjection` | `Microsoft.Extensions.Hosting.Abstractions`, `Microsoft.Extensions.Logging.Abstractions` |
   | `Domain.Messaging.RabbitMq` | `Microsoft.Extensions.Hosting.Abstractions`, `Microsoft.Extensions.Logging.Abstractions` |
   | `Domain.Persistence.DependencyInjection` | `Microsoft.Extensions.Configuration.Abstractions`, `Microsoft.Extensions.DependencyInjection.Abstractions` |

4. In the test project, replace `xunit` 2.5.3 (deprecated) with `xunit.v3` 4.0.4 and add `<OutputType>Exe</OutputType>`. Remove `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk` and `coverlet.collector`; `dotnet test` ran without them in the trial. Keep them, at 4.0.2, 18.13.0 and 10.1.1, only if an IDE test explorer needs them.
5. Correct `ai-instructions/build-and-test.md` to the commands in section 5, and change ".NET 10" to ".NET 11" in `ai-instructions/coding-style.md`. The rest of the docs is PR-02.
6. If D15 says yes: add the repository `.editorconfig` with `root = true`, and run the formatter on `IMessageHandler.cs` and `DbUpExtensions.cs`, which removes their byte-order mark. Leave CA1050 at its default severity for now. As a warning it makes `dotnet format --verify-no-changes` fail on `IAggregateStoreReadRepository`, which PR-15 moves into a namespace. Both points were tried (Appendix A).

**Owner input.** Confirm adding `global.json`, and D15. The target framework and the package updates are approved in section 3.

**Done when.**

- `dotnet build DomainDriverDesign.sln` has 0 errors. Compared with the baseline, the only new warnings are NU1902 for `Azure.Identity` 1.11.3 and `Microsoft.Identity.Client` 4.60.3 in three projects. They appear once the projects target `net11.0`, and PR-05 clears them. There is no NU1510.
- `dotnet test --solution DomainDriverDesign.sln` reports 1 test passed.
- `dotnet build DomainDriverDesign.sln --configuration Release` followed by `dotnet test --solution DomainDriverDesign.sln --configuration Release --no-build` passes.
- If step 6 was done: `dotnet format DomainDriverDesign.sln --verify-no-changes` exits with code 0, and the CA1050 warning of section 2 is gone from the build on the owner's machine.

**Notes.** Packages built after this change need .NET 11, and both consumers target `net8.0`. Publish nothing until D5 is answered.

#### PR-02: Make the docs and agent instructions describe this repository

**Goal.** A reader, human or agent, gets a true picture from the repository's own documents.

**Findings.** STR-05.

**Changes.**

1. `README.md`: purpose, the package list, a quick start (register, define an aggregate, connect, dispatch, read, subscribe), the configuration keys, and the known limitations with a link to this plan.
2. `ai-instructions/project-overview.md` and `ai-instructions/architecture.md`: fill them from section 2 and section 8 of this plan and from the code.
3. `ai-instructions/coding-style.md`: correct the project context. These are class libraries published as NuGet packages; there is no MediatR, CQRS or vertical slice structure here. Remove the copy of the build commands, so that `build-and-test.md` is the only source. Change the testing section to match D2, and the line length to match D15.
4. `AGENTS.md`: remove the "Sample Referenced Files" template section and add a pointer to this plan. Add the `Conventions:` line only if D1 says so.

**Owner input.** D1 and D2. If they are still open, describe the current state and leave the rules as they are.

**Done when.** Every command in the docs runs as written, and no statement contradicts the code.

#### PR-03: Unit test foundation

**Goal.** A unit test project that pins down what works today, so that later changes are protected.

**Findings.** STR-04. In the trial, the fixtures of Appendix B and tests 1 to 9 compiled and passed against `569858b` retargeted to `net11.0`.

**Changes.**

1. Add `tests/Domain.UnitTests` with `xunit.v3`, referencing `Domain`, `Domain.Abstractions`, `Domain.Messaging.Abstractions`, `Domain.Persistence.Abstractions` and `Domain.Persistence.MsSql.DbUp`. Add it to the solution; section 5 has the flag that `dotnet sln add` needs.
2. Add `<InternalsVisibleTo Include="Domain.UnitTests" />` to `Domain.csproj`. `AggregateDispatcher` and `AggregateReader` are internal, and building them through `AddDomain` would need a dependency injection container.
3. Use the fixtures in Appendix B: a sample aggregate and hand-written fakes for `IAggregateUnitOfWork`, `IDomainEventPublisher` and `IAggregateStoreReadRepository`. Use `NullLogger<T>` for logging.

**Tests.** Each must pass against the current code. Tests for known defects are not written here; they come first in the task that fixes the defect.

1. `AddEvent` numbers events 0, 1, 2 and continues from `LatestSequence`; events added in one call share a timestamp.
2. The value objects reject invalid input: an empty id, a blank aggregate or event type, a null sequence, a minimum or future event date.
3. The dispatcher hands the unit of work one store entry and one event row per event, with the aggregate id, aggregate type, sequence and event type.
4. The dispatcher publishes each event after the unit of work completes, in sequence order.
5. The dispatcher publishes nothing when the unit of work throws.
6. The wire message for a sample event has the JSON shape shown in Appendix B. The fake publisher serializes the way `DomainEventPublisher` does, with `JsonConvert.SerializeObject` and default settings.
7. The reader restores the id, type, sequence and public properties, and the loaded aggregate has no uncommitted events.
8. The reader returns null when the store has no row.
9. The DbUp assembly embeds exactly one resource, `Domain.Persistence.MsSql.DbUp.Scripts.0001_CreateDomainPersistence.sql`. This guards the script names against PR-15.

`LatestSequence` is declared non-nullable but is null before the first event. After `Assert.Null(order.LatestSequence)`, converting it to `int` in the same test warns with CS8604. Compare it with a `Sequence` instead: `Assert.Equal(new Sequence(2), order.LatestSequence)`.

**Owner input.** D2.

**Done when.** `dotnet test --solution DomainDriverDesign.sln` runs these tests and all pass. The only production change is the `InternalsVisibleTo` line.

#### PR-04: Integration test harness for SQL Server and RabbitMQ

**Goal.** Tests that run the library against a real database and a real broker. They are the only protection for PR-05, PR-09, PR-10 and PR-11.

**Findings.** STR-04.

**Changes.**

1. Rename `tests/Domain.Messaging.IntegrationTests` to `tests/Domain.IntegrationTests`, drop the placeholder test, and reference `Domain.DependencyInjection` and `Domain.Persistence.MsSql.DbUp`. Update the solution; section 5 has the flag that `dotnet sln add` needs.
2. Provide SQL Server and RabbitMQ as D3 decides. With Testcontainers, start one container of each per test run and check the latest package versions at that time.
3. Provide the dependency injection container, logging and in-memory configuration as D3 decides. The framework reference was tried: `AddLogging()` plus `AddDomain(configuration)` resolved the public services without a broker or a database.
4. Wait on a `TaskCompletionSource` with a timeout. Do not use `Task.Delay` to wait for a message.
5. Add a helper that closes every connection from the broker side, for example by running `rabbitmqctl close_all_connections` inside the RabbitMQ container. PR-09 to PR-11 need it.

**Tests.** They describe the current contract, including its awkward parts.

1. `WithDomainPersistence()` creates both tables in an empty database, and a second run changes nothing.
2. An aggregate saved through `AddDomain` can be loaded again.
3. Two instances with the same id each raise their first event. The second dispatch fails on the unique key of the event table.
4. An event dispatched by one host reaches an `IMessageHandler<T>`, with its sequence and timestamp. The test has to call `IDomainEventPublisher.Connect` and subscribe before it dispatches (FUN-02, FUN-03).
5. Several events of one type from one dispatch arrive in sequence order.
6. Dispatching an event type that no queue is bound to fails after the row is committed (FUN-03). This one was read from the code, not run. If it does not fail, correct FUN-03 and D7 instead of forcing the test. PR-10 changes this test when it applies D7.

**Owner input.** D3, including approval for the new test packages.

**Done when.** All six pass locally with Docker running, and the unit tests still run without Docker through `dotnet test --project tests/Domain.UnitTests/Domain.UnitTests.csproj`.

**Risk.** The owner's machine is Apple Silicon, and SQL Server has no arm64 image, so it runs under emulation there. Start a SQL Server container by hand first. If it does not start, stop and tell the owner.

#### PR-05: Update runtime packages, central package management

**Goal.** Current runtime packages, one place for versions, and a clean vulnerability scan.

**Findings.** STR-09, STR-06. Steps 1 to 4 were applied to a throwaway copy on top of PR-01 (Appendix A).

**Changes.**

1. Add `Directory.Packages.props` with `ManagePackageVersionsCentrally` and `CentralPackageTransitivePinningEnabled`, and remove the `Version` attribute from every `PackageReference`.
2. Use these versions. They were the latest on 2026-12-19; check again.

   | Package | Now | Target | Note |
   | --- | --- | --- | --- |
   | `RabbitMQ.Client` | 7.0.0 | 7.3.1 | |
   | `Microsoft.Data.SqlClient` | 5.2.1 | 8.0.0 | Three major versions. It no longer brings `Azure.Identity` |
   | `Microsoft.Bcl.Cryptography` | not referenced | 11.0.1 | A `PackageVersion` entry only, as a pin. SqlClient 8.0.0 asks for 10.0.15, which has a high-severity advisory (GHSA-jhxf-6qff-p2jg). 10.0.16 and 11.0.1 are fixed |
   | `Microsoft.Extensions.Options.ConfigurationExtensions` | 8.0.0 | 11.0.1 | |
   | `Newtonsoft.Json` | 13.0.3 | 13.0.4 | |
   | `DbUp.Reboot.Core`, `DbUp.Reboot.SqlServer` | 1.8.0 | 1.8.0 | Already the latest; see D13 |
   | `xunit.v3` | 4.0.4 | 4.0.4 | Moves into the central file |

3. Name the package source in `nuget.config`: `<clear />`, then nuget.org as the only source. Every dependency of this repository is on nuget.org. Without this, central package management warns with NU1507 in every project on a machine that has more than one source configured, as the owner's has.
4. Move the `Newtonsoft.Json` reference from `Domain.Messaging.Abstractions`, whose code does not use it, to `Domain.Messaging.RabbitMq`, which calls `JsonConvert` and gets the package only transitively today.
5. Read the release notes for behaviour changes and record what matters in the pull request: the RabbitMQ.Client changelog for 7.1 to 7.3 (publisher confirms, recovery, tracing) and the SqlClient release notes for 6.0, 7.0 and 8.0.

**Trial result.**

- The solution compiled without source changes, and the tests passed.
- The `PackageVersion` entry alone raised `Microsoft.Bcl.Cryptography` to 11.0.1. The packed `DomainDrivenDesign.Domain.Persistence.MsSql` lists it as a dependency, so consumers get the fixed version too. Remove the pin once SqlClient depends on a fixed version.
- The vulnerable, deprecated and outdated scans were empty.
- With transitive pinning, every package that has `Newtonsoft.Json` in its graph lists it as a direct dependency. That is expected.

**Owner input.** The version updates are approved in section 3. Three points go beyond them and need the owner's yes: central package management, the `Microsoft.Bcl.Cryptography` pin, which becomes a direct dependency of the SQL Server package, and nuget.org as the only package source of this repository.

**Done when.**

- The build has 0 errors and no warning that the baseline did not have. NU1902 from PR-01 is gone.
- `dotnet list DomainDriverDesign.sln package --vulnerable --include-transitive` reports nothing, and neither does `--deprecated`.
- Unit and integration tests pass.

**Risk.** Without PR-04 this change is verified only by the build and the unit tests, which do not touch SqlClient or RabbitMQ.Client. If PR-04 is not available, say so in the pull request and get the owner's go-ahead. Applications that sign in to SQL Server with Entra ID may need an extra package now; check the SqlClient 7.0 notes and tell the consumers.

#### PR-06: Continuous integration

**Goal.** Every pull request is built and tested automatically.

**Findings.** STR-04, STR-07. Do this only on the owner's explicit request (D4).

**Changes.**

1. A workflow for pull requests and pushes to `main`: install the SDK from `global.json`, build in Release, run the unit and integration tests, fail on a vulnerable package, run `dotnet format --verify-no-changes`, and pack.
2. If D4 includes publishing: a second workflow that pushes packages to the owner's feed on a version tag, using the workflow's own token. No credentials go into the repository.
3. The owner then protects `main` and requires the check. That is a GitHub setting, not a code change.

**Owner input.** D4, D14.

### Phase 1: fixes that keep the public contracts

Each task starts with the failing tests listed under it.

D5 recommends the first release after this phase. That release is not a numbered task. When the owner asks for it, it is a pull request of its own that sets the version in `Directory.Build.props`, and the commit that is published gets a tag.

#### PR-07: Unit of work: real errors, reusable, null-safe sequence

**Findings.** FUN-07, FUN-08, FUN-21, the SQL half of FUN-05, and the connection string half of FUN-17.

**Tests to write first.**

1. `DoWork` against an unreachable server (a closed local port, `Connect Timeout=1`) fails with `SqlException`. Today it fails with `NullReferenceException` from `Rollback()`. It needs no Docker.
2. A missing `SqlDatabase:ConnectionString` fails with a message that names the key. Today it is the same `NullReferenceException`. The test goes through `AddSqlPersistence`, so it needs a dependency injection container and configuration (D3), not Docker.
3. Integration: two `DoWork` calls on one instance both succeed. Today the second fails, because the connection was disposed.
4. Integration: an entry with a null `LastDomainEventSequence` is written and read back as null.
5. Integration: a database whose `LastDomainEventSequence` column is `NOT NULL` accepts a null sequence after `WithDomainPersistence()` ran. Create the table with the old definition in the test.

**Changes**, in `src/Domain.Persistence.MsSql`, its registration and the DbUp project.

1. Create the `SqlConnection` when the transaction begins and dispose it when the transaction ends. The instance can then be used again, and `BeginTransaction`, `CommitTransaction` and `Rollback` keep working for a caller that uses them directly.
2. Roll back only when a transaction was started. A failing rollback must not replace the original exception.
3. Write `DBNull.Value` for a null sequence and read it with `IsDBNull`.
4. Add script `0002`, which makes `LastDomainEventSequence` nullable where it is not (FUN-21).
5. Check the connection string where the registration reads it.
6. Remove the public mutable field, and replace `SELECT *` with a column list.
7. Add `InternalsVisibleTo` for the unit test project.

This removes the three CS8618 warnings for `_transaction`.

**Keep.** The members of `IAggregateUnitOfWork` stay as they are. PR-16 cleans the interface.

**Owner input.** The new schema script.

#### PR-08: Dispatcher: clear events, save without events, one key

**Findings.** FUN-04, the dispatcher half of FUN-05, FUN-09.

**Tests to write first.** Unit tests with the fakes; Appendix B has the scenarios R1, R2 and R3.

1. A second dispatch of the same instance sends only the events raised since the first.
2. An aggregate with changed state and no events is saved: the entry has a null sequence, no event rows, nothing published.
3. Saving and loading use the same aggregate type key.

**Changes.**

1. In `AggregateDispatcher`: take a copy of the events, call the unit of work, clear `UncommittedEvents`, then publish the copy. The event rows are a lazy query over `UncommittedEvents` today; build them from the copy.
2. Declare `LatestSequence` as nullable on `AggregateRoot` and `IAggregateRoot`, and stop converting a null sequence. This removes two of the CS8618 warnings.
3. Use one rule for the aggregate type key, as D6 decides. Recommended: the key is the class name; the reader keeps using it, and the dispatcher rejects an aggregate whose `AggregateType` differs, with an exception that names both values.

**Owner input.** D6. The nullable annotation on a public property and the new rejection are changes consumers can see.

#### PR-09: Connection provider and RabbitMQ settings validation

**Findings.** FUN-16, FUN-17, ARC-11, the validation part of MIS-07.

**Why before PR-10 and PR-11.** Those tasks create a new channel when one is lost, which calls `GetConnection`. Today that call disposes a connection that is still recovering, and every consumer on it is lost. Fix the provider first.

**Tests to write first.**

1. A `RabbitMq` section without `BoundedContext`, `Username` or `Nodes` fails with a message that names the missing key. Today it binds nulls (R10). It needs a dependency injection container and configuration (D3), not Docker.
2. Integration: close the broker's connections, wait for the shutdown event, and call `GetConnection` before recovery completes. It returns the same connection object, and after recovery an existing consumer receives a new event without a new `Subscribe`. Today the call disposes the recovering connection.

**Changes.**

1. Validate the settings when `IRabbitMqConfiguration` is built: at least one node with a host and a valid port, and non-empty username, password, virtual host and bounded context. Never put the password into a message or a log.
2. Create the connection once and leave recovery to the client. Do not dispose a connection because it is not open. Create another only when none exists yet. A caller that asks during recovery gets the same object, and its channel creation fails until recovery succeeds.
3. Dispose the connection only with the provider, asynchronously, with a synchronous fallback.

#### PR-10: Publisher: connect on demand, time out, declare once

**Findings.** FUN-02, FUN-03, FUN-06, FUN-18, FUN-20, ARC-06.

**Tests to write first.**

1. Integration: a dispatch succeeds when the application never called `Connect`.
2. Integration: publishing works again after the broker closed the connection and the client recovered it.
3. Integration: an event with no bound queue behaves as D7 decides. This replaces test 6 of PR-04.
4. A synchronous `ServiceProvider.Dispose()` does not throw after the publisher and the subscriber were resolved (R9). It needs a dependency injection container (D3), not Docker.
5. A publish that gets no confirm within the timeout fails with a timeout error. If a fake channel is impractical, test the timeout helper on its own.
6. A guard that passes today and must keep passing: disposing the publisher twice does not throw. Consumer B's hosted service disposes it, and then the service provider does.

**Changes.**

1. `Publish` makes sure an open channel exists, reusing the logic of `Connect`, and creates a new one after a shutdown. `Connect` stays on the interface as an optional warm-up; Consumer B calls it. Dispose a channel that is replaced.
2. Add a publish timeout with a new optional setting `RabbitMq:PublishTimeout`, default 30 seconds.
3. Declare each exchange once per channel instead of on every publish.
4. Remove the hand-written confirm tracking: the pending-publish state, the ack, nack and return handlers that complete it, and the sequence-number header. The channel is already created with `publisherConfirmationsEnabled` and `publisherConfirmationTrackingEnabled`, and the client then throws `PublishException` from `BasicPublishAsync` on a nack or a return. Keep the handlers that only log.
5. Implement `IDisposable` on the `DomainEventPublisher` and `DomainEventSubscriber` classes, not on the interfaces.
6. Apply D7.

**Keep.** One publish at a time per channel. The relay of PR-19 publishes in order anyway.

**Owner input.** D7 and the new setting.

#### PR-11: Subscriber: scope per message, recovery, token semantics

**Findings.** FUN-13, FUN-14, FUN-19.

**Tests to write first**, all integration.

1. A scoped dependency of a handler is created once per message and disposed afterwards.
2. Consuming resumes after the broker cancelled the consumer or closed its channel. One way to force it: delete the queue from a second connection, which cancels the consumer.
3. A `Subscribe` that failed because the broker was down can be called again and then consumes.
4. Cancelling the token that was passed to `Subscribe`, after it returned, does not stop acknowledgements.

**Changes.**

1. Inject `IServiceScopeFactory`, create an async scope per delivery and resolve the handlers from it.
2. Restart the consumer after an unexpected channel shutdown or a cancellation by the broker, with a backoff. Remove a registration whose start failed. Let a repeated `Subscribe` restart a dead registration.
3. The caller's token bounds only the `Subscribe` call. The consumer lives until the subscriber is disposed.
4. Log a warning when a message arrives and no handler is registered.

**Keep.** The failure policy stays (nack without requeue). PR-22 changes it together with the queue layout, because queue arguments cannot be changed in place.

**Owner input.** The token change. Both consumers pass their host's stopping token; after this change their consumers stop when the host disposes the subscriber.

### Phase 2: telemetry

Nothing here needs a new package: `ActivitySource`, `Meter` and `DistributedContextPropagator` are part of .NET. Never put event payloads or aggregate state into tags.

#### PR-12: Telemetry in the core: dispatch and read

**Findings.** MIS-06.

**Changes.**

1. One `ActivitySource` and one `Meter` for the core, with public constants for their names in `Domain.Abstractions` (D8).
2. Spans: `dispatch <aggregate type>` around the whole dispatch, with a child `persist <aggregate type>` around the unit of work, and `load <aggregate type>` for the reader.
3. Tags: aggregate type, number of events, outcome; aggregate id only if D8 allows it. On failure set the error status and the exception type.
4. Metrics, with low-cardinality tags only: dispatch duration, events dispatched (by aggregate type and event type), load duration.
5. A "Telemetry" section in the README: the names, and how an application enables them with `AddSource` and `AddMeter`.

**Tests.** Unit tests with `ActivityListener` and `MeterListener`: a dispatch produces the spans with the expected parent and tags; a failing unit of work marks the span as failed; the counters move.

**Owner input.** D8. The names become a public contract.

#### PR-13: Telemetry in messaging: publish, process, trace propagation

**Findings.** MIS-06.

**What the client already does.** RabbitMQ.Client has its own activity sources, `RabbitMQ.Client.Publisher` and `RabbitMQ.Client.Subscriber`, and hooks to inject and extract trace context in message headers. Version 7.3.1 also has `RabbitMQTracingOptions` and `ConnectionTracingOptions`, with `UsePublisherAsParent`, `UseRoutingKeyAsOperationName`, `IncludeMessageSizes` and a propagator; 7.0.0 has neither type. Both versions have a `PublisherHasListeners` check, so the client appears to inject headers only while its publisher source has a listener. Confirm this on the version in use.

**Changes.**

1. A source and a meter for messaging, named as D8 decides.
2. On publish, inject the current trace context into the message headers with `DistributedContextPropagator.Current`, so that a trace continues even when the application has not enabled the client's sources.
3. On receive, use the current activity if the client started one; otherwise extract the context from the headers. Start a `process <queue>` span of kind consumer around the scope and the handlers, with a child span per handler.
4. Tags from the OpenTelemetry messaging conventions: `messaging.system`, `messaging.operation.type`, `messaging.destination.name`, `messaging.rabbitmq.destination.routing_key`.
5. Set the client's tracing options explicitly where the library creates the connection factory.
6. Metrics: messages published and publish duration; messages processed by outcome and process duration.
7. Extend the README section: the client's two source names, and the application-side packages (`OpenTelemetry.Extensions.Hosting` and `OpenTelemetry.Instrumentation.SqlClient`, both 1.22.0 on 2026-12-19).

**Tests.** Integration: a dispatch and the handler that receives its event share one trace id, once with only the library's sources enabled and once with the client's sources enabled as well. A throwing handler marks the process span as failed.

**Owner input.** D8. The change adds `traceparent` and `tracestate` headers to published messages, which is an addition to the wire format.

#### PR-14: Optional package for OpenTelemetry registration

**Findings.** MIS-06.

**Changes.** A new project with `AddDomainInstrumentation()` extensions for `TracerProviderBuilder` and `MeterProviderBuilder`. It depends on `OpenTelemetry.Api` (1.22.0 on 2026-12-19).

**Owner input.** D8. Skip the task if the owner prefers that applications call `AddSource` and `AddMeter` themselves.

### Phase 3: one breaking release

Every task in this phase changes something consumers compile or run against. Each starts with a short design note in its pull request and the owner's approval of that note. The text below is the recommended direction, not an approved design. Publish nothing between these tasks; PR-26 releases them together.

#### PR-15: Renames, type moves and style clean-up

**Findings.** STR-01, STR-02, STR-03, STR-10. No behaviour changes; do it first so that later tasks use the final names.

**Changes.**

1. Give assemblies and root namespaces the names D9 decides. Today only the package ids carry the `DomainDrivenDesign.` prefix.
2. Fix the package id `DomainDrivenDesign.Domain.DependecyInjection`, the solution name `DomainDriverDesign.sln` (docs and CI use it) and the class name `UnpublishedEventWriteRepositroy`.
3. Move `IMessageHandler<T>` into the messaging abstractions project, so that handler projects no longer reference the RabbitMQ package.
4. Put `IAggregateStoreReadRepository` into the persistence abstractions namespace. Then raise CA1050 to a warning in `.editorconfig`, if D15 added the file.
5. Delete `IDomainEventSubscriptionManager`, which has no implementation or caller.
6. Keep the embedded script names. A new project name or root namespace changes them, and DbUp would then run every script again in existing databases. Set `LogicalName` on the embedded scripts so that they stay `Domain.Persistence.MsSql.DbUp.Scripts.<file>`. Test 9 of PR-03 must still pass unchanged.
7. Bring the existing code in line with `coding-style.md`: file-scoped namespaces, `sealed` types, `is null` patterns, and log messages as D16 decides.
8. Optional: move the solution to the `.slnx` format while renaming it. `dotnet sln migrate` converted it in the trial.

**Owner input.** D9 and D16. Sealing a public type is a breaking change.

**Done when.** All tests pass with changes to `using` lines only.

#### PR-16: Aggregate API: encapsulation, cancellation, clock

**Findings.** ARC-07, ARC-08, ARC-09, ARC-10, STR-10.

**Direction.**

1. Raising an event is `protected`; `UncommittedEvents` is read-only to callers; the infrastructure takes and clears events through an explicit interface member.
2. `AggregateRoot<TId>` and `IAggregateReader` require `TId : BaseAggregateId`.
3. `Dispatch`, `Select`, `IMessageHandler.Handle`, the unit of work and the read repository take a `CancellationToken`.
4. Timestamps are UTC and come from an injected `TimeProvider`. Aggregates do not read the clock, and `EventDate` loses its check against the wall clock.
5. `IAggregateUnitOfWork` is reduced to the one operation its caller uses.

Items 3 and 4 are what `coding-style.md` already asks for. This task removes the last two CS8618 warnings. Consumers have to update their aggregates and handlers.

#### PR-17: Message contract v2

**Findings.** ARC-03, the wire half of ARC-05, FUN-15, MIS-04.

**Direction.**

1. Envelope metadata: event id, aggregate id, aggregate type, event type, sequence, time of occurrence in UTC, correlation id, causation id, schema version. Mirror them in the AMQP properties `MessageId`, `Type`, `Timestamp`, `CorrelationId` and `AppId`.
2. One serializer on both sides, with explicit options (D10). Serialize the library's own value objects as plain values.
3. Declare an event's type name once and use it for routing, for the `Type` property and for deserialization, so that `Subscribe<TEvent>()` needs no strings.
4. Decide in D10 whether every domain event is published or only events that opt in.
5. Pin the wire format with contract tests against stored sample messages.

#### PR-18: Outbox, part 1: store publishable messages

**Findings.** FUN-01, ARC-01, part of STR-08.

**Direction.**

1. A new migration script adds to `UnpublishedEventStore`: an event id, a nullable published-at time, an attempt count and the trace context. Add a filtered index over unpublished rows in id order.
2. Mark the rows that exist at migration time as published. They were either published inline or are already lost, and replaying them would duplicate events.
3. Store the payload in the wire format of PR-17, together with the current trace context.
4. `Dispatch` still publishes inline, and marks a row as published when the publish succeeds. From here on an unpublished row can be told apart.

#### PR-19: Outbox, part 2: relay

**Findings.** FUN-01, FUN-02, ARC-01, MIS-01.

**Direction.**

1. A hosted background service reads unpublished rows in id order and in batches, publishes them and marks them.
2. Only one relay is active per database, guarded by `sp_getapplock`. That keeps the order per aggregate when several application instances run.
3. `Dispatch` returns after the commit and signals the relay in process, so that publishing does not wait for the next poll.
4. A failed publish is retried with a backoff. A row is never dropped; repeated failure shows up in a metric and a log.
5. Delivery becomes at-least-once. Say so in the README: handlers have to be idempotent, and the event id makes that possible.
6. Telemetry: the relay's publish span links to the stored trace context; metrics for pending rows and the age of the oldest.

**Tests.** Integration: an event dispatched while the broker is unreachable is delivered once it returns; events of one aggregate arrive in order; two relay instances neither duplicate nor reorder; a restart resumes.

#### PR-20: Outbox, part 3: retention

**Findings.** FUN-01, MIS-01.

**Direction.** Delete published rows older than a configurable age, in batches, with a setting to switch it off and a metric.

#### PR-21: Optimistic concurrency

**Findings.** FUN-11, MIS-02.

**Direction.**

1. A new migration script adds a `Version` column to `AggregateStore`.
2. The aggregate carries the version it was loaded with. The reader sets it, and it is not part of the serialized state.
3. Replace the `MERGE`: insert a new aggregate, otherwise update where the version matches. No row updated means a conflict.
4. A typed `AggregateConcurrencyException` in the abstractions package. A unique-key violation on the first insert maps to it as well.

**Tests.** Two copies loaded, both saved: the second fails with the typed exception. Two first saves of the same id: one fails with it. Test 3 of PR-04 changes to expect the typed exception.

#### PR-22: Consumer topology v2, retry and dead-lettering

**Findings.** ARC-02, FUN-12, MIS-03.

**Direction.**

1. Queue names include the subscriber's identity, so that two services each get their own copy of an event.
2. A service can subscribe to the events of another bounded context.
3. Queue layout as D11 decides. One queue per subscriber and aggregate type keeps the order within an aggregate type.
4. A failed message is requeued up to a delivery limit and then dead-lettered to `<queue>.dead`. A message that cannot be deserialized goes to the dead-letter queue at once.
5. Give the new exchanges and queues new names. The broker rejects a declaration that differs from an existing one, both for queue arguments and for the exchange type. The exchange type already changed once under the same name (ARC-02).
6. Migration notes for the release: the old queues have to be drained and deleted.

#### PR-23: Registration builder, startup service, package layout

**Findings.** ARC-04, MIS-05, part of MIS-07.

**Direction.**

1. `AddDomain(domain => domain.UseSqlServer(...).UseRabbitMq(...))`, with option types validated at startup. This is the shape OpenTelemetry's own registration has.
2. `UseSqlServer` lives in the SQL Server package and `UseRabbitMq` in the RabbitMQ package, so the three `*.DependencyInjection` packages disappear.
3. Handlers and subscriptions are registered declaratively. A hosted service connects, declares the topology and subscribes at startup, and drains in-flight messages at shutdown.
4. Decide whether to keep an `AddDomain(IConfiguration)` overload that reads today's keys.

#### PR-24: Idempotent consumers

**Findings.** MIS-03.

**Direction.** An inbox table keyed by subscriber and event id. A duplicate is acknowledged without running the handlers. The insert should share the transaction of the handler's own save, which needs the unit of work to take part in a transaction it did not open. Write the design note first; this is the least settled task in the plan.

#### PR-25: Stored state: serializer and versioning

**Findings.** ARC-05, FUN-10, MIS-09.

**Direction**, if D12 keeps the current approach.

1. Remove Newtonsoft.Json from `Domain.Abstractions`; ignore `UncommittedEvents` through the serializer's configuration instead of an attribute.
2. One configurable serializer for stored state.
3. A schema version per stored row and a hook that upgrades old state on load.
4. Document what an aggregate has to look like to be stored, and test that rows written by the current version still load.

#### PR-26: Release

**Findings.** STR-07.

**Changes.** Set the version as D5 decides. Tag the commit that is published. Write a changelog and a migration guide that covers each breaking task, the schema scripts and the queue migration. Publish. Open follow-up work for the two consumers (Appendix C).

### Backlog, not sequenced

Each item is its own pull request and needs the owner's go-ahead.

| Item | Findings |
| --- | --- |
| TLS and further connection settings for RabbitMQ, the client-provided connection name included | MIS-07 |
| Settings for schema and table names, queue type, prefetch and consumer concurrency | MIS-07 |
| Health checks for the broker connection, the database and outbox lag. Likely needs a new package | MIS-06 |
| More than one publish in flight | ARC-06 |
| Aggregate deletion | MIS-08 |
| A read API for stored events | MIS-08 |
| In-process domain event handlers | MIS-08 |
| `Entity` and `ValueObject` base types | MIS-08 |
| Event versioning and upcasting | MIS-09 |
| Schema clean-up in a new migration: the duplicate index, the type and nullability of `EventType` | STR-08 |
| Warnings as errors and analyzers, once the CS8618 warnings are gone | STR-06 |
| Package metadata: a README in each package, SourceLink, deterministic builds | STR-06 |
| Move from DbUp.Reboot to mainstream DbUp | D13 |
| A second persistence or messaging provider, after PR-23 | MIS-10 |

## 8. Findings

"Reproduced" means the behaviour was run against commit `569858b`; the scenario numbers refer to Appendix B. "Read" means it follows from the code or the git history and was not run.

### Functional

| Id | Finding | Where | Evidence | Task |
| --- | --- | --- | --- | --- |
| FUN-01 | The outbox is write-only. Rows in `UnpublishedEventStore` are inserted and never read, marked or deleted. Publishing happens inline after the commit, so a crash or broker error at that point loses the message, and the table only grows. | `UnpublishedEventWriteRepositroy.cs`, `AggregateDispatcher.cs`, `0001_CreateDomainPersistence.sql` | Read | PR-18, PR-19, PR-20 |
| FUN-02 | A dispatch commits and then throws when the publisher has no open channel. Nothing in the library calls `IDomainEventPublisher.Connect` since `a955276` removed the hosted service that did, and nothing reconnects after a channel closes. Consumer B works around the first half by calling `Connect` at startup. | `AggregateDispatcher.cs`, `DomainEventPublisher.cs` | Reproduced, R8 | PR-10, PR-19 |
| FUN-03 | Events are published with `mandatory: true`. With no queue bound, the broker returns the message and the publish throws, after the commit. | `DomainEventPublisher.cs` | Read; test 6 of PR-04 will show it | PR-10 |
| FUN-04 | `UncommittedEvents` is never cleared. A second dispatch of the same instance resends every earlier event, which on SQL Server violates the unique key on aggregate and sequence. | `AggregateRoot.cs`, `AggregateDispatcher.cs` | Reproduced, R2 | PR-08 |
| FUN-05 | An aggregate that never raised an event cannot be saved. The null `LatestSequence` throws in `Sequence`'s implicit conversion. The SQL writer (`AddWithValue` with null) and reader (`GetInt32` on NULL) do not handle a null sequence either, although `60c2f1c` made the column and the record nullable. | `Sequence.cs`, `AggregateDispatcher.cs`, `AggregateStoreWriteRepository.cs`, `AggregateStoreReadRepository.cs` | Reproduced, R1, for the conversion; read for SQL | PR-07, PR-08 |
| FUN-06 | Publishing has no timeout. The dispatcher passes `CancellationToken.None`, and the publisher holds a process-wide semaphore while it waits for the broker's confirm. | `AggregateDispatcher.cs`, `DomainEventPublisher.cs` | Read | PR-10 |
| FUN-07 | Database errors are masked. When the connection cannot be opened, `Rollback()` dereferences a transaction that was never created, and the caller gets `NullReferenceException`. | `AggregateUnitOfWork.cs` | Reproduced, R5 and R6 | PR-07 |
| FUN-08 | A unit of work can be used once. `DoWork` disposes its connection, and each dispatcher holds one unit of work, so a dispatcher instance can save one aggregate. | `AggregateUnitOfWork.cs` | Reproduced in part, R7 | PR-07 |
| FUN-09 | Reads and writes use different keys. The writer stores the aggregate's `AggregateType` value; the reader looks up `typeof(TAggregate).Name`. | `AggregateReader.cs`, `AggregateDispatcher.cs` | Reproduced, R3 | PR-08 |
| FUN-10 | State that is not a public property is dropped without an error when the aggregate is serialized. | `AggregateDispatcher.cs`, `PrivateSetterContractResolver.cs` | Reproduced, R4 | PR-25 |
| FUN-11 | Concurrent writers overwrite each other. The `MERGE` has no version check. The unique key on the event table catches the conflict only when both writers raised events, and then as a raw `SqlException`. | `AggregateStoreWriteRepository.cs` | Read | PR-21 |
| FUN-12 | A message whose handling fails is discarded: it is nacked without requeue, and the queue has no dead-letter exchange. There is no retry. | `DomainEventSubscriber.cs` | Read | PR-22 |
| FUN-13 | Consumers do not recover from a closed channel or a cancelled consumer. Both are only logged, `Subscribe` on an existing key returns without restarting it, and a `Subscribe` that failed leaves a dead registration. | `DomainEventSubscriber.cs` | Read | PR-11 |
| FUN-14 | Handlers are resolved from the root service provider, with no scope per message. Scoped services become singletons, and disposable transients such as each unit of work stay referenced until shutdown. | `DomainEventSubscriber.cs`, `Domain.Messaging.DependencyInjection` | Read | PR-11 |
| FUN-15 | `Subscribe<TEvent>(aggregateType, eventType)` takes the CLR type and the routing key separately. A mismatch deserializes into an object with default values, which the handlers then process. | `IDomainEventSubscriber.cs`, `DomainEventSubscriber.cs` | Reproduced, R11 | PR-17 |
| FUN-16 | `GetConnection` disposes any connection that is not open, including one that the client's automatic recovery is restoring. The consumers on it are lost. | `RabbitMqConnectionProvider.cs` | Read | PR-09 |
| FUN-17 | Settings are not validated. Configuration binding does not enforce `required` on `RabbitMqConfiguration`, and a missing connection string surfaces as FUN-07. | `RabbitMqConfiguration.cs`, both `ServiceCollectionExtensions.cs` | Reproduced, R10 and R5 | PR-07, PR-09 |
| FUN-18 | Disposing the service provider synchronously throws, because the publisher and the subscriber implement only `IAsyncDisposable`. | `DomainEventPublisher.cs`, `DomainEventSubscriber.cs` | Reproduced, R9 | PR-10 |
| FUN-19 | The token passed to `Subscribe` is linked into the consumer and used for later acknowledgements. Once it is cancelled, acknowledgements fail and, with a prefetch of 1, the consumer stalls. Both consumers pass a stopping token, so they see this only at shutdown. | `DomainEventSubscriber.cs` | Read | PR-11 |
| FUN-20 | The publisher drops its channel reference on a shutdown or callback error without disposing the channel, and `DisposeAsync` disposes its semaphores before it fails a publish that is in flight. | `DomainEventPublisher.cs` | Read | PR-10 |
| FUN-21 | The schema script was edited after it shipped. `60c2f1c` changed `LastDomainEventSequence` from `INT NOT NULL` to `INT` inside `0001_CreateDomainPersistence.sql`. DbUp does not run a recorded script again, so a database first migrated by an earlier package keeps the `NOT NULL` column and cannot store an aggregate without events. Consumer B referenced `0.1.3-dev` the day before that commit. Packages up to `0.1.1-dev` did not embed the script at all (`14060af` fixed that). | `0001_CreateDomainPersistence.sql` | Read | PR-07 |

### Architectural

| Id | Finding | Task |
| --- | --- | --- |
| ARC-01 | It is not a working outbox. Nothing relays stored events, and the stored payload has a different shape from the wire message (Appendix B). | PR-18, PR-19 |
| ARC-02 | The topology supports only a service consuming its own events. The subscriber builds the exchange name from its own `BoundedContext`. The queue name `{context}.{aggregate}.{event}` has no subscriber identity, so two subscribers would share a queue and split the messages. One queue per event type means events of one aggregate are consumed independently. Names are not versioned: `9a2efe9` changed the exchange type from direct to topic under the same name, which a broker that still holds the old exchange rejects. | PR-22 |
| ARC-03 | Domain events are the public contract. They are serialized from their CLR types, value objects included (`{"Value": ...}`), with no schema version. The envelope carries only a sequence and a timestamp: no event id, aggregate id or correlation id. | PR-17 |
| ARC-04 | The package split does not deliver substitution. `AddDomain` hard-wires SQL Server and RabbitMQ, the `*.DependencyInjection` projects reference the concrete providers, and the core types are internal. Ten packages always ship together at one version. | PR-23 |
| ARC-05 | Persistence is reflection JSON of the aggregate itself. It forces state into public properties and requires a parameterless constructor, puts Newtonsoft.Json into `Domain.Abstractions` for one `[JsonIgnore]`, and has no versioning of stored state. The publisher writes with Newtonsoft.Json while the subscriber reads with System.Text.Json. | PR-17, PR-25 |
| ARC-06 | The publisher allows one publish in flight per process, declares the exchange on every publish, and duplicates the client's confirm tracking in roughly 200 lines. | PR-10, backlog |
| ARC-07 | The aggregate API is not encapsulated. `AddEvent` and `UncommittedEvents` are public and on the interface. `AggregateRoot<TId>` is unconstrained while the dispatcher and reader need `BaseAggregateId`, and the reader's constraint exists only on the implementation. | PR-16 |
| ARC-08 | `Dispatch`, `Select`, the unit of work, the read repository and `IMessageHandler.Handle` take no `CancellationToken`. | PR-16 |
| ARC-09 | There is no clock abstraction. `DateTimeOffset.Now` is read in three places, and `EventDate` rejects values later than the local clock. | PR-16 |
| ARC-10 | `IAggregateUnitOfWork` exposes `BeginTransaction`, `CommitTransaction` and `Rollback` next to `DoWork`. The implementation builds its own connection and repositories and cannot share a transaction with application work. | PR-16 |
| ARC-11 | One connection serves publishing and consuming, and two recovery mechanisms act on it: the client's automatic recovery and the provider's own re-creation (FUN-16). | PR-09 |

### Structural

| Id | Finding | Task |
| --- | --- | --- |
| STR-01 | Assemblies and namespaces are named `Domain`, `Domain.Abstractions` and so on; only the package ids carry the `DomainDrivenDesign.` prefix. A consuming solution with its own `Domain` project collides. | PR-15 |
| STR-02 | `IAggregateStoreReadRepository` sits in the global namespace. `IMessageHandler<T>` declares the namespace `Domain.Messaging.Abstractions` but ships in the RabbitMQ assembly. `IDomainEventSubscriptionManager` has no implementation or caller. | PR-15 |
| STR-03 | Typos in public names: the package id `DomainDrivenDesign.Domain.DependecyInjection`, the solution `DomainDriverDesign.sln`, the class `UnpublishedEventWriteRepositroy`. | PR-15 |
| STR-04 | There are no tests, only a placeholder in a project without project references, and there is no CI. | PR-03, PR-04, PR-06 |
| STR-05 | The docs describe a different project. The README is a title. `project-overview.md` and `architecture.md` hold only a heading. `coding-style.md` describes .NET 10, MediatR and vertical slices. `build-and-test.md` builds Release and then tests Debug with `--no-build`. `AGENTS.md` keeps a template section. | PR-01, PR-02 |
| STR-06 | Build hygiene. Versions are repeated across nine project files. Nullable warnings are not errors. `Domain.Messaging.Abstractions` references three packages its code does not use, and the RabbitMQ project relies on one of them transitively. `Microsoft.Extensions.Hosting.Abstractions` is unused. There is no `global.json`. There is no `.editorconfig`, so analyzer severities and formatting rules come from files outside the repository. `nuget.config` names no source, so the package sources do too. | PR-01, PR-05, backlog |
| STR-07 | Package identity and versioning. All packages are `0.1.6-dev`, bumped by hand, and a published version cannot be traced to a commit: a consumer referenced `0.1.3-dev`, which no commit ever set. Three ids of this family are taken on nuget.org (section 2), one of them this repository's own `DomainDrivenDesign.Domain`, so tooling that asks nuget.org for the latest version of that id gets a different package. | D5, D9, PR-06, PR-26 |
| STR-08 | Schema script. A non-unique index duplicates the unique constraint on `AggregateStore`. `EventType` is a nullable `VARCHAR` beside `NVARCHAR NOT NULL` columns. `dbo` and the table names are fixed. Nothing marks an event row as published. | PR-18, backlog |
| STR-09 | The stack is out of support: `net8.0` ended on 2026-11-10. Packages are behind and carry advisories (Appendix A). | PR-01, PR-05 |
| STR-10 | The code does not follow `coding-style.md`. 12 of 36 source files use block-scoped namespaces. 17 of 30 classes and records are neither sealed, static nor abstract. All 34 log message templates end with a period. Four comparisons use `== null` or `!= null`. No method takes a `CancellationToken` (ARC-08) and nothing uses `TimeProvider` (ARC-09). | PR-15, PR-16 |

### Missing features

| Id | Feature | Task |
| --- | --- | --- |
| MIS-01 | An outbox relay, with clean-up of published rows | PR-19, PR-20 |
| MIS-02 | Optimistic concurrency with a typed conflict exception | PR-21 |
| MIS-03 | Consumer retry with backoff, a dead-letter queue, and idempotency through an event id and an inbox table | PR-22, PR-24 |
| MIS-04 | Envelope metadata: event id, aggregate id, event type, correlation and causation ids, schema version | PR-17 |
| MIS-05 | Declarative handler registration, a hosted service that connects and subscribes at startup, and a graceful drain at shutdown | PR-23 |
| MIS-06 | Observability: OpenTelemetry and health checks | PR-12 to PR-14, backlog |
| MIS-07 | Settings validation at startup, TLS for RabbitMQ, and settings for schema, queue type, prefetch and timeouts | PR-09, PR-23, backlog |
| MIS-08 | Aggregate deletion, a read API for stored events, in-process domain event handlers, and `Entity` and `ValueObject` base types | Backlog |
| MIS-09 | Event versioning, stored-state migration and a configurable serializer | PR-25, backlog |
| MIS-10 | A second persistence or messaging provider | Backlog |

## Appendix A: what was tried on 2026-12-19

Everything here ran on throwaway copies of commit `569858b` with SDK 11.0.101. Nothing from the trials is in the repository. The copies lay outside the owner's home directory, so no `.editorconfig` applied to them.

### Upgrade, step by step

| Step | Change | Result |
| --- | --- | --- |
| 0 | None | Build passes with 7 warnings (CS8618). The placeholder test passes |
| 1 | `net8.0` to `net11.0` in all eleven projects | Build passes. New warnings: NU1510 for nine package references, and NU1902 for `Azure.Identity` 1.11.3 and `Microsoft.Identity.Client` 4.60.3 (moderate, GHSA-m5vv-6r4h-3vj9) in three projects |
| 2 | The nine references removed; RabbitMQ.Client 7.3.1, Microsoft.Data.SqlClient 8.0.0, Newtonsoft.Json 13.0.4, Options.ConfigurationExtensions 11.0.1 | Build passes with no source changes. NU1902 is gone. New warning NU1903: `Microsoft.Bcl.Cryptography` 10.0.15 (high, GHSA-jhxf-6qff-p2jg), required by SqlClient 8.0.0 |
| 3 | `Microsoft.Bcl.Cryptography` pinned to 11.0.1; tests on `xunit.v3` 4.0.4 with `OutputType` `Exe` | `dotnet test DomainDriverDesign.sln` fails: the VSTest target is not supported by Microsoft.Testing.Platform on SDK 10 and later |
| 4 | `global.json` with the `test.runner` entry | 1 test passes. It also passes with `xunit.v3` as the only test package |
| 5 | Checks on the final state | Build: the original 7 warnings. Vulnerable, deprecated and outdated scans: empty. Release build, then test with `--no-build`: passes. Formatter: clean |

### End states of single tasks

| State | Result |
| --- | --- |
| PR-01, steps 1 to 4 | Build: 0 errors, the seven CS8618, and NU1902 for the two packages in three projects. 1 test passed with `dotnet test --solution DomainDriverDesign.sln`, with `dotnet test DomainDriverDesign.sln` and with plain `dotnet test`. Release build, then test with `--no-build`: passed |
| PR-01, step 6: a repository `.editorconfig` with `root = true` and the general and C# sections of the owner's file, without the CA1050 line | At first `dotnet format --verify-no-changes` exits with code 2, for the byte-order mark of the two files. After the formatter ran on those two files, only they had changed, the check exited with 0, and the build warnings were the same. With the CA1050 line kept, the check exits with code 2 for `IAggregateStoreReadRepository` |
| PR-03 on top | The fixtures of Appendix B compiled as printed. Tests 1 to 9 passed. `InternalsVisibleTo` was the only production change, the build had no new warning, and the formatter check passed with the test files in place |
| PR-05, steps 1 to 4, on top | Build: only the seven CS8618. `Microsoft.Bcl.Cryptography` resolved to 11.0.1 from the `PackageVersion` entry alone. Scans: empty. NU1507 appeared in every project until `nuget.config` named one source. `dotnet pack` produced ten packages; the SQL Server package lists `Microsoft.Bcl.Cryptography` 11.0.1 |
| A test project with the ASP.NET Core framework reference | `AddLogging()` and `AddDomain(configuration)` on in-memory configuration resolved `IAggregateDispatcher`, the publisher, the subscriber and the unit of work without a broker or a database. Tests for R6, R9 and R10 saw the behaviour Appendix B describes |

### Other facts

- The base framework of .NET 11.0.1 contains `Microsoft.Extensions.Caching.Abstractions`, `Configuration.Abstractions`, `DependencyInjection.Abstractions`, `Diagnostics.Abstractions`, `FileProviders.Abstractions`, `Hosting.Abstractions`, `Logging.Abstractions`, `Options` and `Primitives`. It does not contain the dependency injection container, `Logging`, `Configuration`, `Configuration.Binder` or `Options.ConfigurationExtensions`.
- `Microsoft.Data.SqlClient` 8.0.0 depends on `Microsoft.Bcl.Cryptography`, `Microsoft.Extensions.Caching.Memory`, `System.Configuration.ConfigurationManager`, `System.Security.Cryptography.Pkcs` and `System.Threading.RateLimiting` at 10.0.15, on `Microsoft.SqlServer.Server`, and on its own `Extensions.Abstractions`, `Internal.Logging` and `SNI.runtime` packages. `Azure.Identity` is no longer in the graph.
- RabbitMQ.Client 7.0.0 has `PublishException` with `IsReturn`. Version 7.3.1 also has `PublishReturnException` and the tracing option types named in PR-13.
- `dotnet sln add` and `dotnet sln migrate` behaved as sections 5 and 7 describe.
- Latest versions on 2026-12-19 of packages that are not referenced yet: `OpenTelemetry.Api`, `OpenTelemetry.Extensions.Hosting` and `OpenTelemetry.Instrumentation.SqlClient` 1.22.0; `RabbitMQ.Client.OpenTelemetry` only as 1.0.0-rc.4; `dbup-core` 6.1.1 and `dbup-sqlserver` 7.2.0.

## Appendix B: reproduction scenarios and test fixtures

The defects were reproduced with a small console program against the public API. It registered `AddLogging()` and `AddDomain(configuration)`, and then the fakes below for `IAggregateUnitOfWork`, `IAggregateStoreReadRepository` and `IDomainEventPublisher`, which replace the real registrations because they come later. It took the dependency injection container and in-memory configuration from the ASP.NET Core shared framework. The program is not in the repository.

| Id | Scenario | Observed on `569858b` | Fixed by |
| --- | --- | --- | --- |
| R1 | Dispatch an aggregate that changed state and never raised an event | `NullReferenceException` in `Sequence`'s implicit conversion; the unit of work is not called | PR-08, PR-07 |
| R2 | Dispatch an instance with two events, add one event, dispatch it again | The second call hands sequences 0, 1 and 2 to the unit of work; five messages are published in total | PR-08 |
| R3 | Save with the aggregate type `order-aggregate`, load with `IAggregateReader<Order, OrderId>` | The reader asks the store for `Order` | PR-08 |
| R4 | Save and load an aggregate that keeps a value in a private field | The field comes back as its default. The id, type, sequence, public properties and a collection exposed read-only are restored | PR-25 |
| R5 | Real unit of work, no connection string configured | `NullReferenceException` from `Rollback()` | PR-07 |
| R6 | Real unit of work, server unreachable | `NullReferenceException` from `Rollback()` after about 2.5 seconds | PR-07 |
| R7 | `OpenAsync` on a disposed `SqlConnection` | `InvalidOperationException`: the ConnectionString property has not been initialized | PR-07 |
| R8 | Dispatch with the real publisher, `Connect` never called | The unit of work commits, then `InvalidOperationException`: publisher channel is not connected | PR-10, PR-19 |
| R9 | `ServiceProvider.Dispose()` after the publisher was resolved | `InvalidOperationException`: the type only implements `IAsyncDisposable` | PR-10 |
| R10 | Bind a `RabbitMq` section without `BoundedContext` and `Username` | It binds, with both values null | PR-09 |
| R11 | Read the publisher's JSON as a different event type with System.Text.Json | An object with default values, no exception | PR-17 |

JSON produced today for the sample aggregate, with ids and timestamps shortened:

```
stored state    {"Customer":"Ada","Lines":["sku-1"],"LatestSequence":{"Value":1},"AggregateId":{"Value":"<guid>"},"AggregateType":{"Value":"order-aggregate"}}
outbox payload  {"DomainEvent":{"OrderId":"<guid>","Customer":"Ada","Type":{"Value":"OrderCreated"}},"EventMetadata":{"Sequence":{"Value":0},"EventDate":{"Value":"<timestamp>"}}}
wire message    {"Message":{"OrderId":"<guid>","Customer":"Ada","Type":{"Value":"OrderCreated"}},"Metadata":{"Sequence":0,"Timestamp":"<timestamp>"}}
```

Fixtures, as a starting point for PR-03. `IAggregateStoreReadRepository` needs no `using` because it is in the global namespace (STR-02).

```csharp
using Domain.Abstractions;
using Domain.Abstractions.ValueObjects;
using Domain.Messaging.Abstractions;
using Domain.Persistence.Abstractions;
using Newtonsoft.Json;

namespace Domain.UnitTests;

public sealed record OrderId : BaseAggregateId
{
    public OrderId(Guid value) : base(value) { }
}

public sealed record OrderCreated(Guid OrderId, string Customer) : IDomainEvent
{
    public EventType Type => "OrderCreated";
}

public sealed record OrderLineAdded(string Sku) : IDomainEvent
{
    public EventType Type => "OrderLineAdded";
}

public sealed class Order : AggregateRoot<OrderId>
{
    private readonly List<string> _lines = [];
    private int _discountPercent;

    public Order() { }

    public Order(OrderId id, string aggregateType) : base(id, aggregateType) { }

    public string? Customer { get; private set; }

    public IReadOnlyCollection<string> Lines => _lines;

    public void Create(string customer)
    {
        Customer = customer;
        AddEvent(new OrderCreated(AggregateId, customer));
    }

    public void AddLine(string sku)
    {
        _lines.Add(sku);
        AddEvent(new OrderLineAdded(sku));
    }

    public void Rename(string customer) => Customer = customer;

    public void ApplyDiscount(int percent) => _discountPercent = percent;

    public int GetDiscount() => _discountPercent;
}

public sealed class Recorder
{
    public List<(AggregateStoreEntry Entry, List<UnpublishedEvent> Events)> Commits { get; } = [];

    public List<(string AggregateType, string EventType, string Json)> Published { get; } = [];

    public List<string> ReadTypes { get; } = [];
}

public sealed class FakeUnitOfWork(Recorder recorder) : IAggregateUnitOfWork
{
    public Task BeginTransaction() => Task.CompletedTask;

    public Task CommitTransaction() => Task.CompletedTask;

    public Task Rollback() => Task.CompletedTask;

    public Task DoWork(AggregateStoreEntry aggregateStoreEntry, IEnumerable<UnpublishedEvent> unpublishedEvents)
    {
        recorder.Commits.Add((aggregateStoreEntry, unpublishedEvents.ToList()));
        return Task.CompletedTask;
    }

    public void Dispose() { }
}

public sealed class FakePublisher(Recorder recorder) : IDomainEventPublisher
{
    public Task Connect(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task Publish<TEvent>(string aggregateType, string eventType, Envelope<TEvent> message, CancellationToken cancellationToken)
    {
        recorder.Published.Add((aggregateType, eventType, JsonConvert.SerializeObject(message)));
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public sealed class FakeReadRepository(Recorder recorder) : IAggregateStoreReadRepository
{
    public Task<AggregateStoreEntry?> Select(Guid aggregateId, string aggregateType)
    {
        recorder.ReadTypes.Add(aggregateType);
        var entry = recorder.Commits.Select(c => c.Entry).LastOrDefault(e => e.AggregateId == aggregateId);
        return Task.FromResult(entry);
    }
}
```

## Appendix C: work outside this repository

These are not tasks of this plan. Raise them with the owner when the related task is done.

- Both consumers have to move to .NET 11 before they can take a package built after PR-01.
- A consumer that restores from the owner's feed and from nuget.org should map `DomainDrivenDesign.*` to the owner's feed, because of the name clash in STR-07.
- Consumer B is on the current version. It is affected by every behaviour change of Phase 1, by D7 most of all, and by the schema scripts from PR-07 on. Its database may still have the `NOT NULL` column of FUN-21.
- Consumer A is on `0.1.1-dev`. Before Phase 3 reaches it, it has to cross the January 2026 rewrite:
  - The RabbitMQ settings changed from a `Uri` to nodes, username, password and virtual host.
  - Exchanges changed from direct to topic under the same name. A broker that still holds the old exchanges rejects the new declaration until they are deleted.
  - Queues changed from one per aggregate type to one quorum queue per event type.
  - Nothing connects the publisher any more; the application has to call `Connect` (FUN-02).
  - Its `Subscribe` calls pass a service name and an aggregate name where the parameters are the aggregate type and the event type. The signature has not changed, so the calls still compile and then bind queues that receive nothing.
  - Its package version did not embed the schema script (FUN-21). Check which tables its database has before it runs a newer DbUp package.
- Both consumers call `WithDomainPersistence()` and are affected by D13.
