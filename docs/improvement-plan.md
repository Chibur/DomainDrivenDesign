# DomainDrivenDesign improvement plan

Created 2026-12-19 against commit `569858b` on `main`, and updated the same day with the owner's answers (section 3) and the review of the trial (Appendix A). Nothing in this plan has been implemented yet.

This document is a handover. It holds the findings of a review of this repository, the decisions the owner has made, and the work split into tasks. Each task is one pull request.

## 1. How to use this plan

1. Read sections 2 to 5 once. They give the baseline, the decisions and the rules that apply to every task.
2. Take the first task in section 6 whose status is `todo` and whose dependencies are `done`. Do not start a task early and do not combine tasks.
3. Read the task in section 7 and every finding it cites in section 8.
4. If the task lists owner input, get it before writing code. Section 3 has the answers the owner already gave, section 4 the open decisions, each with a recommendation.
5. Before you change anything, build and test `main` and note the warnings and the test counts. That is your baseline.
6. Do the work as one pull request against `main`, with the development skill and its reviewer agent (section 5). Update the task's status in section 6 in the same pull request.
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

- The code is at `569858b`, 27 commits. The next commit on `main`, `deabbc6`, adds this plan and changes no code. Local and GitHub agree. The GitHub repository is public. It has no pull requests, issues, releases, workflows or branch protection.
- `dotnet build DomainDriverDesign.sln` gives 0 errors. A clean checkout has 7 warnings, all CS8618: `AggregateId`, `AggregateType` and `LatestSequence` (twice) in `AggregateRoot.cs`, and `_transaction` in three files of `Domain.Persistence.MsSql`. The checkout on the owner's machine has an eighth, CA1050 for `IAggregateStoreReadRepository`, because a `.editorconfig` in the owner's home directory applies to it (STR-06).
- `dotnet test DomainDriverDesign.sln` passes its single placeholder test.
- `dotnet format DomainDriverDesign.sln --verify-no-changes` reports nothing in a clean checkout. On the owner's machine it exits with code 2: `CHARSET` for `IMessageHandler.cs` and `DbUpExtensions.cs`, which start with a byte-order mark, and the CA1050 warning.
- All tracked text files use LF line endings. There is no `.editorconfig`, `global.json` or `Directory.Packages.props`. `nuget.config` lists no sources, so the sources of the user's own NuGet configuration apply.

### Toolchain

- .NET SDK 11.0.101 was installed on the owner's development machine (macOS, Apple Silicon) on 2026-12-19, next to 8.0.204 and 8.0.416. The .NET 11.0.1 and ASP.NET Core 11.0.1 runtimes came with it. There is no `global.json`, so 11.0.101 is the SDK in use.
- All projects still target `net8.0`. .NET 8 reached end of support on 2026-11-10. .NET 11.0.1 is the latest release; .NET 11 and .NET 10 are both supported until 2028-11-14.
- The Docker client is installed. The Docker daemon was not reachable when checked, so start it before the integration tasks.
- PowerShell (`pwsh`) is not installed. Two checks of the reviewer agent run through it, its work log and its test replay, and it reports them as not run without it.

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
| Add `global.json` as PR-01 shows it | Owner, 2026-12-19 |
| In PR-05: central package management, the `Microsoft.Bcl.Cryptography` pin, and nuget.org as the repository's only package source | Owner, 2026-12-19 |
| The team conventions take priority over `ai-instructions/coding-style.md`, which is outdated | Owner, 2026-12-19 |

The owner answered six of the numbered decisions on 2026-12-19. They keep their ids, because the tasks refer to them.

| Id | Answer | Applies to |
| --- | --- | --- |
| D1 | The repository adopts the team conventions and follows them without exceptions. PR-01 adds the line `Conventions: development skill` to `AGENTS.md`, so that every pull request of this plan is done and reviewed under them | Section 5, PR-01 |
| D2 | Unit tests follow the conventions: xUnit asserts, AutoFixture and NSubstitute. They go into a new project `tests/Domain.UnitTests`, with shared helpers in a new project `tests/Domain.Tests.Shared`. Approved test-only packages: `AutoFixture.Xunit3` 4.19.0, `AutoFixture.AutoNSubstitute` 4.18.1 and `NSubstitute` 5.3.0 | PR-03 |
| D3 | Integration tests start SQL Server and RabbitMQ with Testcontainers. Approved test-only packages: `Testcontainers.MsSql` and `Testcontainers.RabbitMq`, 4.17.0 on 2026-12-19. A test project that needs a dependency injection container, logging or configuration takes the ASP.NET Core framework reference, which adds no package | PR-03, PR-04 |
| D15 | The repository gets its own `.editorconfig` with `root = true`; Appendix B prints it. The line length is 130 columns, as the conventions set it (STY-1). After the answer, the trial review took two lines of the owner's file out of the printed one: they switched off CA1716 and IDE0058 without a stated reason, and neither rule reports anything in this repository | PR-01, PR-15 |
| D16 | `ai-instructions/coding-style.md` is deleted, and none of its rules stays as a repository rule. The ones without a counterpart in the conventions were its member order and other layout advice, names without abbreviations, the enum rules, no flag arguments, `UnreachableException` only for unreachable code, times passed into domain methods as values, and a final period for an exception message but not for a log message. New messages follow the existing ones, which is what the conventions ask for where they set no rule of their own. All 34 log message templates in the code end with a period | PR-02, PR-15 |
| D18 | The nine package references that .NET 11 makes redundant are removed, as step 3 of PR-01 lists them. The trial review found that nobody had approved this removal by name; the owner approved it after the second round | PR-01 |

## 4. Open decisions for the owner

Ask the owner when the first task that needs the answer comes up. A recommendation is not an approval. D1, D2, D3, D15, D16 and D18 are answered and listed in section 3.

| Id | Question | Recommendation | Needed by |
| --- | --- | --- | --- |
| D4 | Add a CI workflow, and publish packages from it? `AGENTS.md` forbids touching CI files without an explicit request. Should CI also run the broker tests? The conventions keep them local-only (INT-4), although GitHub-hosted runners have Docker | Yes to the workflow and to publishing, after PR-03. Publish only from a version tag, so that every published version maps to a commit (STR-07). The broker tests are the owner's call: without them CI does not exercise the publisher or the subscriber | PR-06 |
| D5 | Versioning: which version follows `0.1.6-dev`, and when are packages published? The conventions derive the version from conventional commits in CI (PKG-8) | Publish nothing until Phase 1 is merged, then `0.2.0-dev`; Phase 3 ends in `1.0.0` or higher. Settle together with D4 whether CI derives the version | Before anything is published; PR-26 at the latest |
| D6 | What is the key of an aggregate type: the class name, or a declared name? | The class name, enforced on write (PR-08). Both consumers already pass the class name | PR-08 |
| D7 | What happens when an event is published and no queue is bound? Today the publish throws after the commit, and Consumer B raises an event type that it does not subscribe to | Publish without the `mandatory` flag, so that a missing subscriber is not an error for the publisher | PR-10 |
| D8 | Telemetry names, whether the aggregate id may be a span tag, and whether to ship a registration package that depends on `OpenTelemetry.Api` | Sources and meters named `DomainDrivenDesign.Domain` and `DomainDrivenDesign.Domain.Messaging`; aggregate id on spans only; decide on the extra package at PR-14 | PR-12 |
| D9 | Naming scheme for assemblies, namespaces and package ids | Assembly name and root namespace equal the package id. Choose ids that are free on nuget.org; three of this family are taken (section 2). A prefix of the owner's own is the safest choice | PR-15 |
| D10 | Message contract v2: serializer, envelope fields, and whether every domain event is published or only marked ones | System.Text.Json on both sides; fields listed in PR-17; publish only events that opt in | PR-17 |
| D11 | Queue layout and failure policy | One queue per subscriber and aggregate type; requeue up to a delivery limit, then dead-letter | PR-22 |
| D12 | Stored state: keep serializing the aggregate itself, or persist an explicit state object? | Keep it for now, add a schema version column and an upgrade hook | PR-25 |
| D13 | Stay on DbUp.Reboot (no release since July 2024) or move to mainstream DbUp (`dbup-sqlserver` 7.2.0)? Moving changes the builder type that consumers pass to `WithDomainPersistence()` | Move in Phase 3, together with the other breaking changes, and check first that the journal of executed scripts carries over | Backlog |
| D14 | Code coverage under Microsoft.Testing.Platform. The conventions list coverlet for a test project (TXU-1), but `coverlet.collector`, which the test projects reference, collects only under VSTest | Leave coverage out until CI exists, then choose. `coverlet.MTP` would be a new test-only package. It was tried (Appendix A) and needs settings work before it is of use | PR-06 |
| D17 | The conventions give connecting, subscribing and disposing to the application (PKG-4, HOST-1), and `a955276` removed the library's own hosted service. Three proposals of this plan touch that. (a) `Publish` opens a channel when there is none (PR-10). (b) The outbox relay runs as a background service (PR-19). (c) A hosted service of the library connects and subscribes at startup (PR-23) | (a) Yes. It brings a lost channel back, and a forgotten `Connect` no longer loses an event; the application still calls `Connect` at startup. (b) The library provides the relay, and the application switches it on with a registration call of its own. (c) No. The application's own hosted service keeps doing that, as Consumer B's does | PR-10 |

## 5. Rules for every pull request

**Team conventions.** The owner decided that this repository adopts the team conventions and follows them without exceptions (D1). They are the rules of the development skill, and its reviewer agent checks the same rules. The skill is part of the owner's agent setup, not of this repository. An agent that does not have it stops and asks the owner. Ids such as STY-1, PKG-4 or TST-2 in this plan are rule ids of the conventions. The findings of section 8 have two digits and the prefixes FUN, ARC, STR and MIS.

- PR-01 adds the `Conventions:` line to `AGENTS.md` as its first change. The owner's decision puts PR-01 itself in the conventions' scope too.
- Do every task with the development skill, and have the reviewer agent review it before the pull request is opened.
- This plan says what to change. The conventions say how: test design, logging, cancellation, registration, migrations, formatting. Where a task's text and the conventions differ, the conventions win. Tell the owner before you write code if the difference changes what the task delivers, say so in the pull request, and correct this plan.
- The conventions take priority over `ai-instructions/coding-style.md` as well. That file is outdated (section 3, STR-05). Take no rule from it. PR-02 deletes it (D16).
- The conventions leave existing code as it is: do not seal, rename or restyle code that your task does not otherwise change. PR-15 is the task that brings the existing code in line (STR-10). New code follows the conventions even where its neighbours do not yet. A new log message, for example, is a source-generated `[LoggerMessage]` method (LOG-1), although the existing ones call the logger directly until PR-15.

**Repository rules.** From `AGENTS.md` and the conventions:

- Do not add or update a NuGet package without the owner's approval.
- Do not change CI/CD files unless the owner asks.
- Keep secrets, tokens and personal data out of code, configuration, logs and telemetry.

**Ask the owner before** changing a shipped public API, a message, schema or configuration contract, an acknowledge or retry policy, a package or framework version, or project references, unless section 3 or the task records the approval. Name the approval in the pull request. The conventions list the contracts of a library (PKG-6) and the checks for a change that consumers compile against (PKG-11).

**Baseline first.** Build and test `main` before you change anything, and note the warning codes and the test counts. Compare against that, not against the numbers in section 2: they depend on the machine.

**Tests first.** For a fix or new behaviour, write the test, run it and see it fail for the reason the task describes. Then change production code. A build error or zero tests run does not count as a failing test. A refactoring has no failing test: name the tests that cover it and run them before and after.

**Checks.** Run each as its own command and read the test counts.

```
dotnet build DomainDriverDesign.sln
dotnet test DomainDriverDesign.sln                                     # until PR-01 is merged
dotnet test --solution DomainDriverDesign.sln                          # from PR-01 on
dotnet test --project tests/Domain.UnitTests/Domain.UnitTests.csproj   # one project, from PR-03 on
dotnet test --project <test project> --filter-class "*<class name>"    # one class; --filter-method "*<test name>" for one test
dotnet format DomainDriverDesign.sln --include <files>                 # then again with --verify-no-changes
dotnet list DomainDriverDesign.sln package --vulnerable --include-transitive
```

**Tool behaviour found in the trial.**

- Add a project to `DomainDriverDesign.sln` by hand. It takes seven lines: a `Project` and `EndProject` pair with a new GUID after the last project of its solution folder, four rows under `ProjectConfigurationPlatforms`, and one row under `NestedProjects`. `dotnet sln DomainDriverDesign.sln add <project>` is no alternative with SDK 11.0.101. Without `--include-references false` it prints that the project was added, then "Solution folder 'src' already contains a project with the filename ..." for a project that the new one references, exits with code 1 and leaves the file unchanged. With the flag it rewrites the file: `x64` and `x86` platforms for every project and a moved `SolutionProperties` section, 125 added lines for two projects where 14 are needed.
- Until PR-01 adds the repository's `.editorconfig` (D15), the build and `dotnet format` follow any `.editorconfig` above the checkout. Section 2 shows the difference on the owner's machine.
- The base framework has no dependency injection container, no `AddLogging` and no in-memory configuration. A test project that needs them takes the ASP.NET Core framework reference (D3). If a test needs no database and no broker, keep it apart from the tests that start Docker containers, so that it runs without Docker.
- `dotnet format --include` with paths that match no file exits with code 0 and formats nothing. In zsh an unquoted variable that holds several paths is one argument, so pass the paths one by one or as an array.

**Migration scripts.** DbUp records each executed script by its embedded resource name, today `Domain.Persistence.MsSql.DbUp.Scripts.0001_CreateDomainPersistence.sql`, and does not run a recorded script again.

- Never change the content or the resource name of a script that has shipped. FUN-21 shows what happens when one is edited.
- A schema change is a new numbered script next to `0001_CreateDomainPersistence.sql`. DATA-11 has the rules for it: guards that make a second run harmless, explicit constraint names, no database name.
- Test a new script against a database that already holds rows, and update the schema document in the same pull request.
- The test for behaviour 9 of PR-03 lists the script names. Add the new name there.

**A pull request is done when:**

- It contains only its task. Unrelated findings go into this plan, not into the diff.
- Build and tests pass, and the build has no warning that the baseline did not have, unless the task says so.
- The formatter was run on the touched files, then verified. Changed lines are at most 130 columns long; the formatter does not check that (STY-1).
- The reviewer agent reviewed the change, and the pull request says what it found and what was done about it.
- Documents that the change makes wrong are updated in the same pull request.
- No test was deleted, skipped or weakened. A test that pins behaviour which the task changes on purpose is updated, and the pull request says so.
- Its description says what changed, which findings it closes, which checks ran with their results, what did not run, and which approvals it relies on.
- Section 6 of this plan shows the new status.

Creating branches, commits and pull requests follows the rules of the agent doing the work. If it needs the owner's approval to commit or push, it asks. Commit messages start with `feat:`, `fix:`, `docs:`, `chore:`, `refactor:` or `ci:` and mark a breaking change (PKG-8).

## 6. Task overview

Status values: `todo`, `in progress`, `done`, `blocked`. Sizes: S is under about 100 changed lines, M up to about 400, L more.

| Task | Title | Phase | Depends on | Breaks consumers | Owner input | Size | Status |
| --- | --- | --- | --- | --- | --- | --- | --- |
| PR-01 | Retarget to .NET 11 and move the tests to xunit.v3 | 0 | none | Yes, needs .NET 11 | none | S | todo |
| PR-02 | Make the docs and agent instructions describe this repository | 0 | PR-01 | No | none | M | todo |
| PR-03 | Unit test foundation | 0 | PR-01 | No | none | M | todo |
| PR-04 | Integration test harness for SQL Server and RabbitMQ | 0 | PR-03 | No | Project rename | M | todo |
| PR-05 | Update runtime packages, central package management | 0 | PR-01, ideally PR-04 | Possibly | none | S | todo |
| PR-06 | Continuous integration | 0 | PR-03 | No | D4, D14 | S | todo |
| PR-07 | Unit of work: real errors, reusable, null-safe sequence | 1 | PR-03, PR-04 | No, adds a schema script | The new script, the connection factory | M | todo |
| PR-08 | Dispatcher: clear events, save without events, one key | 1 | PR-03 | Behaviour | D6 | M | todo |
| PR-09 | Connection provider and RabbitMQ settings validation | 1 | PR-04, PR-05 | Behaviour | none | M | todo |
| PR-10 | Publisher: connect on demand, time out, declare once | 1 | PR-09 | Behaviour | D7, D17 | L | todo |
| PR-11 | Subscriber: scope per message, recovery, token semantics | 1 | PR-09 | Behaviour | Token lifetimes | M | todo |
| PR-12 | Telemetry in the core: dispatch and read | 2 | PR-08 | No | D8 | M | todo |
| PR-13 | Telemetry in messaging: publish, process, trace propagation | 2 | PR-10, PR-11, PR-12 | No, adds headers | D8 | M | todo |
| PR-14 | Optional package for OpenTelemetry registration | 2 | PR-13 | No | D8 | S | todo |
| PR-15 | Renames, type moves and style clean-up | 3 | PR-13 | Yes | D9 | L | todo |
| PR-16 | Aggregate API: encapsulation, cancellation, clock | 3 | PR-15 | Yes | Design | L | todo |
| PR-17 | Message contract v2 | 3 | PR-16 | Yes | D10 | L | todo |
| PR-18 | Outbox, part 1: store publishable messages | 3 | PR-17 | Schema | Design | M | todo |
| PR-19 | Outbox, part 2: relay | 3 | PR-18 | Yes | Design, D17 | L | todo |
| PR-20 | Outbox, part 3: retention | 3 | PR-19 | No | none | S | todo |
| PR-21 | Optimistic concurrency | 3 | PR-16 | Yes | Design | M | todo |
| PR-22 | Consumer topology v2, retry and dead-lettering | 3 | PR-17 | Yes | D11 | L | todo |
| PR-23 | Registration per package, package layout, graceful drain | 3 | PR-19, PR-22 | Yes | Design, D17 | L | todo |
| PR-24 | Idempotent consumers | 3 | PR-21, PR-22 | Schema | Design | L | todo |
| PR-25 | Stored state: serializer and versioning | 3 | PR-16 | Yes | D12 | M | todo |
| PR-26 | Release | 3 | All of Phase 3 that is planned | n/a | D5 | S | todo |

## 7. Tasks

### Phase 0: foundation

#### PR-01: Retarget to .NET 11 and move the tests to xunit.v3

**Goal.** The repository adopts the team conventions (D1). Every project targets `net11.0`, `global.json` sets the SDK and the test runner, and the only new build warning is the advisory that PR-05 clears.

**Findings.** STR-09, STR-06, STR-05. The whole task was applied to a throwaway copy, built, tested and reviewed (Appendix A).

**Changes.** First add the line `Conventions: development skill` to `AGENTS.md` (D1), and in its section 2 one sentence: the conventions take priority over `coding-style.md`. The rest of that file is PR-02.

1. Add `global.json`. The `test` entry is required: with xunit.v3 on SDK 10 or later, `dotnet test` otherwise fails with "Testing with VSTest target is no longer supported by Microsoft.Testing.Platform". `rollForward` is `latestFeature`: a machine that has a later 11.0 SDK builds without an edit, and analyser and formatter results can then differ between machines. `latestPatch` is the stricter setting.

   ```json
   {
     "sdk": { "version": "11.0.101", "rollForward": "latestFeature" },
     "test": { "runner": "Microsoft.Testing.Platform" }
   }
   ```

2. Set `TargetFramework` to `net11.0` in all eleven projects. Move `TargetFramework`, `ImplicitUsings`, `Nullable`, `Authors`, `PackageLicenseExpression` and `RepositoryUrl` into `Directory.Build.props`, so that the next retarget is one line. Add `<LangVersion>latest</LangVersion>` there (PKG-2); the build was the same with it. PKG-2 also asks for warnings as errors, which PR-16 switches on. Where a line or a whole `ItemGroup` goes, in this step or the next, take its neighbouring blank line along, so that no group starts or ends with a blank line.
3. Remove the nine package references that .NET 11 makes redundant (D18). The base framework now contains these assemblies, and NuGet warns with NU1510 when they are referenced:

   | Project | Remove |
   | --- | --- |
   | `Domain` | `Microsoft.Extensions.Logging.Abstractions` |
   | `Domain.Messaging.Abstractions` | `Microsoft.Extensions.Configuration.Abstractions`, `Microsoft.Extensions.DependencyInjection.Abstractions` |
   | `Domain.Messaging.DependencyInjection` | `Microsoft.Extensions.Hosting.Abstractions`, `Microsoft.Extensions.Logging.Abstractions` |
   | `Domain.Messaging.RabbitMq` | `Microsoft.Extensions.Hosting.Abstractions`, `Microsoft.Extensions.Logging.Abstractions` |
   | `Domain.Persistence.DependencyInjection` | `Microsoft.Extensions.Configuration.Abstractions`, `Microsoft.Extensions.DependencyInjection.Abstractions` |

4. In the test project, replace `xunit` 2.5.3 (deprecated) with `xunit.v3` 4.0.4 and add `<OutputType>Exe</OutputType>`. Add a file `AssemblyAttributes.cs` with `[assembly: CaptureConsole]`, which the conventions ask of an xunit.v3 project (TXU-1). Update `xunit.runner.visualstudio` to 4.0.2, `Microsoft.NET.Test.Sdk` to 18.13.0 and `coverlet.collector` to 10.1.1. The conventions list these three for an xUnit test project (TXU-1). `dotnet test` on Microsoft.Testing.Platform uses none of them: the first two serve test explorers that still run through VSTest, and D14 is about coverage. The tests ran with and without them in the trial.
5. Correct `ai-instructions/build-and-test.md` to the commands in section 5. The rest of the docs is PR-02.
6. Add the repository `.editorconfig` that Appendix B prints (D15). It is the general and the C# part of the file in the owner's home directory, with `root = true` and with 130 columns instead of 200. Its three analyser lines are left out. Two switched off CA1716 and IDE0058: neither rule reports anything in this repository, and the conventions want a stated reason before a rule is switched off. The third raised CA1050 to a warning, which makes `dotnet format --verify-no-changes` fail on `IAggregateStoreReadRepository` until PR-15 moves that type into a namespace. Run the formatter on `IMessageHandler.cs` and `DbUpExtensions.cs`, which removes their byte-order mark. All of this was tried (Appendix A).

**Owner input.** None. Section 3 records the approval of the `Conventions:` line (D1), the priority over `coding-style.md`, the target framework, the package updates, `global.json`, the `.editorconfig` (D15) and the removal of the nine package references (D18).

**Done when.**

- `dotnet build DomainDriverDesign.sln` has 0 errors. Compared with the baseline, the only new warnings are NU1902 for `Azure.Identity` 1.11.3 and `Microsoft.Identity.Client` 4.60.3 in three projects. They appear once the projects target `net11.0`, and PR-05 clears them. There is no NU1510.
- `dotnet test --solution DomainDriverDesign.sln` reports 1 test passed.
- `dotnet build DomainDriverDesign.sln --configuration Release` followed by `dotnet test --solution DomainDriverDesign.sln --configuration Release --no-build` passes.
- `dotnet format DomainDriverDesign.sln --verify-no-changes` exits with code 0, and the CA1050 warning of section 2 is gone from the build on the owner's machine.
- `AGENTS.md` has the `Conventions:` line and the sentence about `coding-style.md`, and the reviewer agent accepts the repository as in scope.

**Notes.**

- Packages built after this change need .NET 11, and both consumers target `net8.0`. Mark the break in the commit message (PKG-8), for example `feat!: target net11.0` with a `BREAKING CHANGE:` footer. The version in `Directory.Build.props` stays as it is, and nothing is published, until D5 is answered.
- The build and one placeholder test are all that verifies this task. Nothing in the repository runs the retargeted packages against SQL Server or RabbitMQ before PR-04, so the reviewer agent reports its integration check as not run. Say so in the pull request.

#### PR-02: Make the docs and agent instructions describe this repository

**Goal.** A reader, human or agent, gets a true picture from the repository's own documents, and finds the documents the conventions expect.

**Findings.** STR-05.

**Changes.**

1. `AGENTS.md`: remove the "Sample Referenced Files" template section and add a pointer to this plan. The conventions use `AGENTS.md` as the index of a repository's documents, so it has to lead to each of these: the architecture, the contracts the packages publish (the wire message, the exchange and queue names, the configuration keys), the schema of the two tables, and the known gaps, for which this plan is the document.
2. `README.md`: purpose, the package list, a quick start (register, define an aggregate, connect, dispatch, read, subscribe), the configuration keys, and the known limitations with a link to this plan.
3. `ai-instructions/project-overview.md` and `ai-instructions/architecture.md`: fill them from section 2 and section 8 of this plan and from the code. They hold the contracts and the schema that step 1 names.
4. Delete `ai-instructions/coding-style.md` (D16). Section 2 of `AGENTS.md`, which includes the file today, names the conventions instead. The sentence about the file's priority, which PR-01 put there, goes with the include.

**Owner input.** None. D16 is answered.

**Done when.** Every command in the docs runs as written, no statement contradicts the code or the conventions, and nothing links to `coding-style.md` any more.

#### PR-03: Unit test foundation

**Goal.** Unit tests in the conventions' form that pin down what works today, so that later changes are protected.

**Findings.** STR-04. This task was tried in full on 2026-12-19 (Appendix A): the files of Appendix B compiled as printed, and 19 tests for the nine behaviours below passed against `569858b` retargeted to `net11.0`.

**Changes.**

1. Add `tests/Domain.Tests.Shared`, a class library for what tests share (TST-1): the sample aggregate, the `[AutoMoqData]` and `[InlineAutoMoqData]` attributes, the customisation and the specimen builders. It references `Domain.DependencyInjection`, takes the ASP.NET Core framework reference (D3) and holds the three packages that D2 approves.
2. Add `tests/Domain.UnitTests` with the four packages of the existing test project and the assembly-level `[assembly: CaptureConsole]` (TXU-1), referencing the shared project and `Domain.Persistence.MsSql.DbUp`. Add both projects to the solution by hand, as section 5 describes.
3. Start from the files in Appendix B: both project files, the shared files and one test class as a pattern.
4. Reach the code through the public registration with substitutes swapped in (PKG-9): `AddLogging()`, `AddDomain(configuration)`, then `Replace` for `IAggregateUnitOfWork`, `IDomainEventPublisher` and `IAggregateStoreReadRepository`. `AddDomain` reads no configuration until a real service is resolved, so an empty configuration is enough.
5. Write one `<Sut>_Should` class per type under test (TST-2), each in its own file. One unit test project serves all packages, so its folders carry the mirror that TST-1 asks for. The tests for `src/Domain` sit in the project root. The tests for `src/Domain.<Name>` sit in a folder `<Name>` with the subfolders of the source, for example `Abstractions/ValueObjects/Sequence_Should.cs`. `src/Domain` has no folders today. If it gets one that is named like a sibling project, the two would share a test folder; settle that when it happens.

**Behaviours to pin.** Each must pass against the current code. Tests for known defects are not written here; they come first in the task that fixes the defect.

1. `AddEvent` numbers events 0, 1, 2 across calls and `LatestSequence` follows; it is null before the first event.
2. The value objects reject invalid input: an empty id, a blank aggregate or event type, a null sequence, a minimum or future event date.
3. The dispatcher hands the unit of work one store entry and one event row per event, with the aggregate id, aggregate type, sequence, event type and timestamp. The stored state and the payload of an event row are the JSON that Appendix B shows.
4. The dispatcher publishes each event after the unit of work completes, in sequence order.
5. The dispatcher publishes nothing when the unit of work throws.
6. The dispatcher publishes each event in an envelope that carries the event, its sequence and its timestamp. The JSON on the wire is pinned in PR-04, against the real publisher.
7. The reader restores the id, type, sequence and public properties from a stored state in that shape. The test writes the state out; the dispatcher does not produce it. The loaded aggregate has no uncommitted events.
8. The reader returns null when the store has no row.
9. `WithDomainPersistence()` makes DbUp discover exactly one script, `Domain.Persistence.MsSql.DbUp.Scripts.0001_CreateDomainPersistence.sql`. This guards the script names against PR-15. The upgrade engine lists its scripts without a database.

**Notes from the trial.**

- `AutoFixture.AutoNSubstitute` 4.18.1 accepts NSubstitute below 6.0.0 and resolves 2.0.3 unless a newer one is referenced. 5.3.0 is the latest it accepts; 6.2.0 warns with NU1608.
- An inline attribute of `AutoFixture.Xunit3` passes the fixture factory to its base constructor. Passing an attribute instance instead compiles, and then fails when the test runs. No test of this task has a data row next to generated parameters, so `[InlineAutoMoqData]` is unused at first; a throwaway test ran through the printed attribute.
- AutoFixture picks the parameterless constructor of the sample aggregate, which leaves its id null. Appendix B therefore has a specimen builder for it.
- A sample event is a `sealed record` with `required` properties and a constant for its type name (STY-6, MSG-1). AutoFixture fills such a record.
- With `ConfigureMembers`, a substitute's unconfigured `Select` returns a generated entry. The test for a missing row has to return null explicitly.
- The event rows reach `DoWork` as a lazy query over the aggregate. Copy them inside `Arg.Do`, at the time of the call.
- Read what a test needs from `UncommittedEvents` before the dispatch, as the printed tests do. PR-08 clears that collection.
- The JSON of behaviours 3 and 7 is a contract, because rows that are already stored have to keep loading (PKG-6). The tests write the expected shape out as an anonymous object and serialize it with System.Text.Json. The expectation then does not come from Newtonsoft.Json, which writes and reads the state in production. Both write a `DateTimeOffset` as the same text; eight values were compared. The same holds for the other kinds used here: plain strings, `Guid` and `int`. The two can write a `double` or a character that needs escaping differently, so compare first when a later test adds one. A difference shows as a failing test.
- No test pins that events added in one call share a timestamp. The aggregate reads the clock itself, so such a test could pass by chance (TST-14). PR-16 makes the clock injectable.
- For the future event date use `DateTimeOffset.MaxValue`. It is in the future on every machine, so the test reads no clock (TST-10).
- `LatestSequence` is declared non-nullable but is null before the first event. After `Assert.Null(order.LatestSequence)`, converting it to `int` in the same test warns with CS8604. Compare it with a `Sequence` instead.
- `Domain.Tests.Shared` references the SQL Server package through `Domain.DependencyInjection`, so the NU1902 warning of PR-01 shows for it too until PR-05.

**Owner input.** None. D2 and D3 are answered.

**Done when.** `dotnet test --solution DomainDriverDesign.sln` runs these tests and all pass. No file under `src` changes; the tests need no `InternalsVisibleTo`. The only new warning is the NU1902 that the notes describe.

#### PR-04: Integration test harness for SQL Server and RabbitMQ

**Goal.** Tests that run the library against a real database and a real broker. They are the only protection for PR-05, PR-09, PR-10 and PR-11.

**Findings.** STR-04.

**Changes.**

1. Rename `tests/Domain.Messaging.IntegrationTests` to `tests/Domain.IntegrationTests`, drop the placeholder test, and reference `Domain.Tests.Shared`, which brings `Domain.DependencyInjection`, and `Domain.Persistence.MsSql.DbUp`. Change the project's entry in the solution by hand (section 5).
2. Start SQL Server and RabbitMQ with Testcontainers (D3), one container of each per test run. The database fixture runs the real migration through `WithDomainPersistence()` (INT-1). The packages were 4.17.0 on 2026-12-19; check again. In that version the parameterless constructors of the builders are obsolete and warn with CS0618, so pass the image name.
3. The dependency injection container, logging and in-memory configuration come from the ASP.NET Core framework reference (D3). It was tried: `AddLogging()` plus `AddDomain(configuration)` resolved the public services without a broker or a database.
4. Wait on a `TaskCompletionSource` with a timeout. Do not use `Task.Delay` to wait for a message.
5. Add a helper that closes every connection from the broker side, for example by running `rabbitmqctl close_all_connections` inside the RabbitMQ container. PR-09 to PR-11 need it.
6. Follow the conventions' rules for integration tests (INT-1 to INT-6). Two of them shape these tests. Each broker test gets its own exchange and queues (INT-3); this library derives their names from `BoundedContext`, so give each test its own bounded context. Broker fixtures carry the local-only category (INT-4).

**Tests.** They describe the current contract, including its awkward parts.

1. `WithDomainPersistence()` creates both tables in an empty database, and a second run changes nothing.
2. An aggregate saved through `AddDomain` can be loaded again.
3. Two instances with the same id each raise their first event. The second dispatch fails on the unique key of the event table.
4. An event dispatched by one host reaches an `IMessageHandler<T>`, with its sequence and timestamp. The test has to call `IDomainEventPublisher.Connect` and subscribe before it dispatches (FUN-02, FUN-03).
5. Several events of one type from one dispatch arrive in sequence order.
6. Dispatching an event type that no queue is bound to fails after the row is committed (FUN-03). This one was read from the code, not run. If it does not fail, correct FUN-03 and D7 instead of forcing the test. PR-10 changes this test when it applies D7.
7. The message body on the broker has the JSON shape that Appendix B shows as the wire message. Read the raw body with a plain consumer on a queue of the test's own.

**Owner input.** The rename of the test project in step 1; without a yes, the tests go into the existing project under its name. D3 is answered and approves the two Testcontainers packages.

**Done when.** All seven pass locally with Docker running, and the unit tests still run without Docker through `dotnet test --project tests/Domain.UnitTests/Domain.UnitTests.csproj`. If Docker is not available, report these tests as not run; do not skip or stub them (INT-6).

**Risk.** The owner's machine is Apple Silicon, and SQL Server has no arm64 image, so it runs under emulation there. Start a SQL Server container by hand first. If it does not start, stop and tell the owner.

#### PR-05: Update runtime packages, central package management

**Goal.** Current runtime packages, one place for versions, and a clean vulnerability scan.

**Findings.** STR-09, STR-06. Steps 1 to 4 were applied to a throwaway copy on top of PR-01 and PR-03 (Appendix A).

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
   | The other test packages of PR-01, PR-03 and PR-04 | as added | check again | Move into the central file. NSubstitute stays below 6.0.0 for as long as `AutoFixture.AutoNSubstitute` requires it |

3. Name the package source in `nuget.config`: `<clear />`, then nuget.org as the only source. Every dependency of this repository is on nuget.org. Without this, central package management warns with NU1507 in every project on a machine that has more than one source configured, as the owner's has.
4. Move the `Newtonsoft.Json` reference from `Domain.Messaging.Abstractions`, whose code does not use it, to `Domain.Messaging.RabbitMq`, which calls `JsonConvert` and gets the package only transitively today.
5. Read the release notes for behaviour changes and record what matters in the pull request: the RabbitMQ.Client changelog for 7.1 to 7.3 (publisher confirms, recovery, tracing) and the SqlClient release notes for 6.0, 7.0 and 8.0.

**Trial result.**

- The solution compiled without source changes, and the tests passed.
- The `PackageVersion` entry alone raised `Microsoft.Bcl.Cryptography` to 11.0.1. The packed `DomainDrivenDesign.Domain.Persistence.MsSql` lists it as a dependency, so consumers get the fixed version too. Remove the pin once SqlClient depends on a fixed version.
- The vulnerable and deprecated scans were empty. The outdated scan named only NSubstitute, which stays below 6.0.0.
- With transitive pinning, every package that has `Newtonsoft.Json` in its graph lists it as a direct dependency. That is expected.

**Owner input.** None. Section 3 records the approval of the version updates, of central package management, of the `Microsoft.Bcl.Cryptography` pin, which becomes a direct dependency of the SQL Server package, and of nuget.org as the only package source of this repository.

**Done when.**

- The build has 0 errors and no warning that the baseline did not have. NU1902 from PR-01 is gone.
- `dotnet list DomainDriverDesign.sln package --vulnerable --include-transitive` reports nothing, and neither does `--deprecated`.
- Unit and integration tests pass.

**Risk.** Without PR-04 this change is verified only by the build and the unit tests, which do not touch SqlClient or RabbitMQ.Client. If PR-04 is not available, say so in the pull request and get the owner's go-ahead. Applications that sign in to SQL Server with Entra ID may need an extra package now; check the SqlClient 7.0 notes and tell the consumers.

#### PR-06: Continuous integration

**Goal.** Every pull request is built and tested automatically.

**Findings.** STR-04, STR-07. Do this only on the owner's explicit request (D4).

**Changes.**

1. A workflow for pull requests and pushes to `main`: install the SDK from `global.json`, build in Release, run the unit tests and the integration tests that D4 allows in CI, fail on a vulnerable package, run `dotnet format --verify-no-changes`, and pack. The conventions have rules for this task: PKG-2 for the build settings in CI, PKG-8 for versions and commit messages, INT-4 and TST-12 for the tests that stay local.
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

1. Create the `SqlConnection` when the transaction begins and dispose it when the transaction ends. The instance can then be used again, and `BeginTransaction`, `CommitTransaction` and `Rollback` keep working for a caller that uses them directly. The conventions want one connection factory per area as the only place that creates connections (DATA-2). Propose it to the owner with this task: an internal type that also owns the check of step 5.
2. Roll back only when a transaction was started. A failing rollback must not replace the original exception.
3. Write `DBNull.Value` for a null sequence and read it with `IsDBNull`.
4. Add script `0002`, which makes `LastDomainEventSequence` nullable where it is not (FUN-21).
5. Check the connection string where the registration reads it.
6. Remove the public mutable field, and replace `SELECT *` with a column list.

This removes the three CS8618 warnings for `_transaction`. The tests reach the unit of work through the registration, as in PR-03, so no `InternalsVisibleTo` is needed.

**Keep.** The members of `IAggregateUnitOfWork` stay as they are. PR-16 cleans the interface.

**Owner input.** The new schema script, and the connection factory of step 1.

#### PR-08: Dispatcher: clear events, save without events, one key

**Findings.** FUN-04, the dispatcher half of FUN-05, FUN-09.

**Tests to write first.** Unit tests in the form of PR-03; Appendix B has the scenarios R1, R2 and R3.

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

1. Validate the settings when `IRabbitMqConfiguration` is built: at least one node with a host and a valid port, and non-empty username, password, virtual host and bounded context. Never put the password into a message or a log. PKG-4 and CFG-1 describe how the conventions validate options; `IRabbitMqConfiguration` stays the contract in this phase.
2. Create the connection once and leave recovery to the client. Do not dispose a connection because it is not open. Create another only when none exists yet. A caller that asks during recovery gets the same object, and its channel creation fails until recovery succeeds.
3. Dispose the connection only with the provider, asynchronously, with a synchronous fallback.

#### PR-10: Publisher: connect on demand, time out, declare once

**Findings.** FUN-02, FUN-03, FUN-06, FUN-18, FUN-20, ARC-06.

**Tests to write first.**

1. Integration, if D17 allows it: a dispatch succeeds when the application never called `Connect`.
2. Integration: publishing works again after the broker closed the connection and the client recovered it.
3. Integration: an event with no bound queue behaves as D7 decides. This replaces test 6 of PR-04.
4. A synchronous `ServiceProvider.Dispose()` does not throw after the publisher and the subscriber were resolved (R9). It needs a dependency injection container (D3), not Docker.
5. A publish that gets no confirm within the timeout fails with a timeout error. If a substitute for the channel is impractical, test the timeout helper on its own.
6. A guard that passes today and must keep passing: disposing the publisher twice does not throw. Consumer B's hosted service disposes it, and then the service provider does.

**Changes.**

1. As D17 decides. Recommended: `Publish` makes sure an open channel exists, reusing the logic of `Connect`, and creates a new one after a shutdown. `Connect` stays on the interface, and the application keeps calling it at startup, as Consumer B does. Dispose a channel that is replaced.
2. Add a publish timeout with a new optional setting `RabbitMq:PublishTimeout`, default 30 seconds.
3. Declare each exchange once per channel instead of on every publish.
4. Remove the hand-written confirm tracking: the pending-publish state, the ack, nack and return handlers that complete it, and the sequence-number header. The channel is already created with `publisherConfirmationsEnabled` and `publisherConfirmationTrackingEnabled`, and the client then throws `PublishException` from `BasicPublishAsync` on a nack or a return. Keep the handlers that only log.
5. Implement `IDisposable` on the `DomainEventPublisher` and `DomainEventSubscriber` classes, not on the interfaces.
6. Apply D7.

**Keep.** One publish at a time per channel. The relay of PR-19 publishes in order anyway.

**Owner input.** D7, D17 and the new setting.

#### PR-11: Subscriber: scope per message, recovery, token semantics

**Findings.** FUN-13, FUN-14, FUN-19.

**Tests to write first**, all integration.

1. A scoped dependency of a handler is created once per message and disposed afterwards.
2. Consuming resumes after the broker cancelled the consumer or closed its channel. One way to force it: delete the queue from a second connection, which cancels the consumer.
3. A `Subscribe` that failed because the broker was down can be called again and then consumes.
4. When the token passed to `Subscribe` is cancelled while a handler runs, that message is still acknowledged, and no further message is delivered to that consumer.

**Changes.**

1. Inject `IServiceScopeFactory`, create an async scope per delivery and resolve the handlers from it.
2. Restart the consumer after an unexpected channel shutdown or a cancellation by the broker, with a backoff. Remove a registration whose start failed. Let a repeated `Subscribe` restart a dead registration.
3. Keep the token lifetimes apart, as PKG-5 describes. Cancelling the token passed to `Subscribe` stops that consumer: no further message is delivered to it. Acknowledging, rejecting and closing use `CancellationToken.None`, so that a message in flight is still settled.
4. Log a warning when a message arrives and no handler is registered.

**Keep.** The failure policy stays (nack without requeue). PR-22 changes it together with the queue layout, because queue arguments cannot be changed in place.

**Owner input.** The token lifetimes. Both consumers pass their host's stopping token. It keeps stopping their consumers at shutdown, but in order: no new deliveries, and the message in flight is acknowledged.

### Phase 2: telemetry

Nothing here needs a new package: `ActivitySource`, `Meter` and `DistributedContextPropagator` are part of .NET. Never put event payloads or aggregate state into tags.

#### PR-12: Telemetry in the core: dispatch and read

**Findings.** MIS-06.

**Changes.**

1. One `ActivitySource` and one `Meter` for the core, held in the area's `Diagnostics` class (LOG-6), with public constants for their names in `Domain.Abstractions` (D8).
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

**Owner input.** D8. The change adds `traceparent` and `tracestate` headers to published messages. That is an addition to the wire format, which needs the owner's confirmation and a version note (PKG-6).

#### PR-14: Optional package for OpenTelemetry registration

**Findings.** MIS-06.

**Changes.** A new project with `AddDomainInstrumentation()` extensions for `TracerProviderBuilder` and `MeterProviderBuilder`. It depends on `OpenTelemetry.Api` (1.22.0 on 2026-12-19).

**Owner input.** D8. Skip the task if the owner prefers that applications call `AddSource` and `AddMeter` themselves.

### Phase 3: one breaking release

Every task in this phase changes something consumers compile or run against. Each starts with a short design note in its pull request and the owner's approval of that note. The note says which contract changes, gives the version note for it (PKG-6), and says what breaks for a consumer that was compiled against the old packages (PKG-11). The text below is the recommended direction, not an approved design. Publish nothing between these tasks; PR-26 releases them together.

#### PR-15: Renames, type moves and style clean-up

**Findings.** STR-01, STR-02, STR-03, STR-10. No behaviour changes; do it first so that later tasks use the final names.

**Changes.**

1. Give assemblies and root namespaces the names D9 decides. Today only the package ids carry the `DomainDrivenDesign.` prefix.
2. Fix the package id `DomainDrivenDesign.Domain.DependecyInjection`, the solution name `DomainDriverDesign.sln` (docs and CI use it) and the class name `UnpublishedEventWriteRepositroy`.
3. Move `IMessageHandler<T>` into the messaging abstractions project, so that handler projects no longer reference the RabbitMQ package.
4. Put `IAggregateStoreReadRepository` into the persistence abstractions namespace. Then raise CA1050 to a warning in `.editorconfig`.
5. Delete `IDomainEventSubscriptionManager`, which has no implementation or caller.
6. Keep the embedded script names. A new project name or root namespace changes them, and DbUp would then run every script again in existing databases. Set `LogicalName` on the embedded scripts so that they stay `Domain.Persistence.MsSql.DbUp.Scripts.<file>`. The test for behaviour 9 of PR-03 must still pass unchanged.
7. Bring the existing code in line with the conventions (STR-10): file-scoped namespaces, `sealed` types, `is null` patterns, lines within 130 columns, and log calls as source-generated `[LoggerMessage]` methods (LOG-1). The message texts stay as they are (D16). The conventions otherwise leave existing code alone (STY-7, STY-8), so the owner's approval of this task's design note is what allows these changes.
8. Optional: move the solution to the `.slnx` format while renaming it. `dotnet sln migrate` converted it in the trial.

**Owner input.** D9. Sealing a public type is a breaking change.

**Done when.** All tests pass with changes to `using` lines only.

#### PR-16: Aggregate API: encapsulation, cancellation, clock

**Findings.** ARC-07, ARC-08, ARC-09, ARC-10, STR-10, part of STR-06.

**Direction.**

1. Raising an event is `protected`; `UncommittedEvents` is read-only to callers; the infrastructure takes and clears events through an explicit interface member.
2. `AggregateRoot<TId>` and `IAggregateReader` require `TId : BaseAggregateId`.
3. `Dispatch`, `Select`, `IMessageHandler.Handle`, the unit of work and the read repository take a `CancellationToken`.
4. Timestamps are UTC and come from an injected `TimeProvider`. Aggregates do not read the clock, and `EventDate` loses its check against the wall clock.
5. `IAggregateUnitOfWork` is reduced to the one operation its caller uses.

Items 3 and 4 are what the conventions ask for (CAN-1, DIP-4). The tests of this task control the clock (TST-10), and they include the timestamp behaviour that PR-03 could not pin. This task removes the last two CS8618 warnings. Once they are gone, switch on `TreatWarningsAsErrors` in `Directory.Build.props` (PKG-2). Consumers have to update their aggregates and handlers.

#### PR-17: Message contract v2

**Findings.** ARC-03, the wire half of ARC-05, FUN-15, MIS-04.

**Direction.**

1. Envelope metadata: event id, aggregate id, aggregate type, event type, sequence, time of occurrence in UTC, correlation id, causation id, schema version. Mirror them in the AMQP properties `MessageId`, `Type`, `Timestamp`, `CorrelationId` and `AppId`.
2. One serializer on both sides, with explicit options (D10). Serialize the library's own value objects as plain values.
3. Declare an event's type name once, as a constant (MSG-1), and use it for routing, for the `Type` property and for deserialization, so that `Subscribe<TEvent>()` needs no strings.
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

1. A background service reads unpublished rows in id order and in batches, publishes them and marks them. Who registers and starts it, the library or the application, follows D17.
2. Only one relay is active per database, guarded by `sp_getapplock`. That keeps the order per aggregate when several application instances run.
3. `Dispatch` returns after the commit and signals the relay in process, so that publishing does not wait for the next poll.
4. A failed publish is retried with a backoff. A row is never dropped; repeated failure shows up in a metric and a log.
5. Delivery becomes at-least-once. Say so in the README: handlers have to be idempotent, and the event id makes that possible.
6. Telemetry: the relay's publish span links to the stored trace context; metrics for pending rows and the age of the oldest.

**Tests.** Integration: an event dispatched while the broker is unreachable is delivered once it returns; events of one aggregate arrive in order; two relay instances neither duplicate nor reorder; a restart resumes; a relayed event keeps its event id, its correlation id and its trace context (INT-8).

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

#### PR-23: Registration per package, package layout, graceful drain

**Findings.** ARC-04, MIS-05, part of MIS-07.

**Direction.**

1. Registration as PKG-4 asks: one `Add...` extension on `IServiceCollection` per package, with options validated at startup, where the registration of an add-on does not call the core's. Today the core's `AddDomain` calls both providers. The first version of this plan proposed a builder, `AddDomain(domain => domain.UseSqlServer(...).UseRabbitMq(...))`; choose it only if the owner prefers it to PKG-4.
2. Each registration lives in the package it registers, so the three `*.DependencyInjection` packages disappear and the core no longer pulls in a database client or a broker client (PKG-3).
3. Shutdown drains in-flight messages before the channel closes.
4. Only if D17 says so: handlers and subscriptions are registered declaratively, and a hosted service of the library connects, declares the topology and subscribes at startup. Otherwise the application's own hosted service keeps doing that (HOST-1).
5. Decide whether to keep an `AddDomain(IConfiguration)` overload that reads today's keys.

#### PR-24: Idempotent consumers

**Findings.** MIS-03.

**Direction.** An inbox table keyed by subscriber and event id. A duplicate is acknowledged without running the handlers. The insert should share the transaction of the handler's own save, which needs the unit of work to take part in a transaction it did not open (DATA-6). MSG-5 in the conventions shows one shape for that: a save call that hands the connection and the transaction to a callback. Write the design note first; this is the least settled task in the plan.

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
| Settings for prefetch and consumer concurrency. Table names, exchange and queue names and the queue type stay fixed: the conventions treat them as wire contracts that are not configurable (PKG-6) | MIS-07 |
| Health checks for the broker connection, the database and outbox lag. Likely needs a new package | MIS-06 |
| More than one publish in flight | ARC-06 |
| Aggregate deletion | MIS-08 |
| A read API for stored events | MIS-08 |
| In-process domain event handlers | MIS-08 |
| `Entity` and `ValueObject` base types | MIS-08 |
| Event versioning and upcasting | MIS-09 |
| Schema clean-up in a new migration: the duplicate index, the type and nullability of `EventType` | STR-08 |
| Analyzers for the build (PKG-2) | STR-06 |
| Package metadata: a README in each package, SourceLink, deterministic builds | STR-06 |
| Move from DbUp.Reboot to mainstream DbUp | D13 |
| A second persistence or messaging provider, after PR-23 | MIS-10 |

## 8. Findings

"Reproduced" means the behaviour was run against commit `569858b`; the scenario numbers refer to Appendix B. "Read" means it follows from the code or the git history and was not run.

### Functional

| Id | Finding | Where | Evidence | Task |
| --- | --- | --- | --- | --- |
| FUN-01 | The outbox is write-only. Rows in `UnpublishedEventStore` are inserted and never read, marked or deleted. Publishing happens inline after the commit, so a crash or broker error at that point loses the message, and the table only grows. | `UnpublishedEventWriteRepositroy.cs`, `AggregateDispatcher.cs`, `0001_CreateDomainPersistence.sql` | Read | PR-18, PR-19, PR-20 |
| FUN-02 | A dispatch commits and then throws when the publisher has no open channel. Since `a955276` removed the library's hosted service, connecting is the application's job, which is also what the conventions expect (PKG-4); Consumer B calls `Connect` at startup. Nothing protects an application that does not, and nothing re-creates a channel after it closes. | `AggregateDispatcher.cs`, `DomainEventPublisher.cs` | Reproduced, R8 | PR-10, PR-19 |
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
| STR-06 | Build hygiene. Versions are repeated across nine project files. Nullable warnings are not errors. `Domain.Messaging.Abstractions` references three packages its code does not use, and the RabbitMQ project relies on one of them transitively. `Microsoft.Extensions.Hosting.Abstractions` is unused. There is no `global.json`. There is no `.editorconfig`, so analyzer severities and formatting rules come from files outside the repository. `nuget.config` names no source, so the package sources do too. | PR-01, PR-05, PR-16, backlog |
| STR-07 | Package identity and versioning. All packages are `0.1.6-dev`, bumped by hand, and a published version cannot be traced to a commit: a consumer referenced `0.1.3-dev`, which no commit ever set. Three ids of this family are taken on nuget.org (section 2), one of them this repository's own `DomainDrivenDesign.Domain`, so tooling that asks nuget.org for the latest version of that id gets a different package. | D5, D9, PR-06, PR-26 |
| STR-08 | Schema script. A non-unique index duplicates the unique constraint on `AggregateStore`. `EventType` is a nullable `VARCHAR` beside `NVARCHAR NOT NULL` columns. Nothing marks an event row as published. | PR-18, backlog |
| STR-09 | The stack is out of support: `net8.0` ended on 2026-11-10. Packages are behind and carry advisories (Appendix A). | PR-01, PR-05 |
| STR-10 | The code does not follow the conventions adopted with D1. 12 of 36 source files use block-scoped namespaces (STY-2). 17 of 30 classes and records are neither sealed, static nor abstract (STY-7). Four comparisons use `== null` or `!= null` (STY-10). All 34 log calls go to the logger directly instead of source-generated methods (LOG-1). 20 lines in 7 files are longer than 130 columns (STY-1). The methods that ARC-08 lists take no `CancellationToken` (CAN-1), and nothing uses `TimeProvider` (ARC-09, DIP-4). | PR-15, PR-16 |

### Missing features

| Id | Feature | Task |
| --- | --- | --- |
| MIS-01 | An outbox relay, with clean-up of published rows | PR-19, PR-20 |
| MIS-02 | Optimistic concurrency with a typed conflict exception | PR-21 |
| MIS-03 | Consumer retry with backoff, a dead-letter queue, and idempotency through an event id and an inbox table | PR-22, PR-24 |
| MIS-04 | Envelope metadata: event id, aggregate id, event type, correlation and causation ids, schema version | PR-17 |
| MIS-05 | A graceful drain at shutdown. Declarative handler registration and a hosted service that connects and subscribes at startup only if D17 says so | PR-23 |
| MIS-06 | Observability: OpenTelemetry and health checks | PR-12 to PR-14, backlog |
| MIS-07 | Settings validation at startup, TLS for RabbitMQ, and settings for prefetch and timeouts | PR-09, PR-23, backlog |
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
| PR-01, steps 1 to 4 | Build: 0 errors, the seven CS8618, and NU1902 for the two packages in three projects. 1 test passed with `dotnet test --solution DomainDriverDesign.sln`, with `dotnet test DomainDriverDesign.sln` and with plain `dotnet test`. Release build, then test with `--no-build`: passed. The result was the same with the three packages of step 4 updated and with them removed, with `LangVersion` set to `latest`, and with `[assembly: CaptureConsole]` added |
| PR-01, step 6: the `.editorconfig` of Appendix B | At first `dotnet format --verify-no-changes` exits with code 2, for the byte-order mark of the two files. After the formatter ran on those two files, only they had changed, the check exited with 0, and the build warnings were the same. With the CA1050 line kept, the check exits with code 2 for `IAggregateStoreReadRepository`. With and without the lines for CA1716 and IDE0058, the build and the check gave the same results. With `root = true`, a `.editorconfig` in a folder above the copy had no effect any more |
| PR-03 on top | The files of Appendix B compiled as printed. 19 tests for the nine behaviours passed, 20 in the solution. No file under `src` changed, and no `InternalsVisibleTo` was needed. The only new warning was NU1902 for `Domain.Tests.Shared`. The formatter check passed, and no line was longer than 129 columns. Added by hand, the two projects took 14 lines in the solution file. Changes made on purpose to the dispatcher, the reader, `EventDate` and the script name made the matching tests fail and no others. `dotnet test --project <project> --filter-class "*<name>"` ran one class, and `--filter-method` one test |
| PR-05, steps 1 to 4, on top | Build: only the seven CS8618. `Microsoft.Bcl.Cryptography` resolved to 11.0.1 from the `PackageVersion` entry alone. The 20 tests passed, the JSON tests of PR-03 among them. Vulnerable and deprecated scans: empty. The outdated scan named only NSubstitute, which `AutoFixture.AutoNSubstitute` holds below 6.0.0. NU1507 appeared in every project until `nuget.config` named one source. `dotnet pack` produced ten packages; the SQL Server package lists `Microsoft.Bcl.Cryptography` 11.0.1 |
| `Testcontainers.MsSql` and `Testcontainers.RabbitMq` 4.17.0 in a test project | They restored and compiled on `net11.0`, and the scans named no vulnerable or deprecated package. No container was started, because the Docker daemon was not running |
| `coverlet.MTP` 10.1.1 in place of `coverlet.collector` | `dotnet test --project <project> --coverlet` passed and wrote a JSON and a Cobertura report. They covered only `Domain.Tests.Shared`, also with include filters for the packages (D14) |
| A test project with the ASP.NET Core framework reference | `AddLogging()` and `AddDomain(configuration)` on in-memory configuration resolved `IAggregateDispatcher`, the publisher, the subscriber and the unit of work without a broker or a database. Tests for R6, R9 and R10 saw the behaviour Appendix B describes |

### Review of the trial

The reviewer agent reviewed PR-01 and PR-03 together, on a throwaway copy that had the `Conventions:` line, and accepted the copy as in scope.

| Round | Result |
| --- | --- |
| 1 | Verdict "needs attention", 4.4 of 5. No blocker or major finding, ten minor ones. PR-01, PR-03 and the files of Appendix B hold the fixes |
| 2 | Verdict "needs attention", 4.9 of 5. Eight findings fixed, one withdrawn, no new finding. One minor finding was left: the removal of the nine package references in step 3 of PR-01 had no approval by name. The owner approved it afterwards (D18) |

Three checks ran in neither round, and the reviewer gives no better verdict while a check has not run. The integration check did not run because the repository has no integration test before PR-04. The reviewer's work log and test replay need PowerShell (section 2). The plan's text changed after the second round, by the owner's answers D16 and D18 and one note in PR-03; the printed files did not.

### Other facts

- The base framework of .NET 11.0.1 contains `Microsoft.Extensions.Caching.Abstractions`, `Configuration.Abstractions`, `DependencyInjection.Abstractions`, `Diagnostics.Abstractions`, `FileProviders.Abstractions`, `Hosting.Abstractions`, `Logging.Abstractions`, `Options` and `Primitives`. It does not contain the dependency injection container, `Logging`, `Configuration`, `Configuration.Binder` or `Options.ConfigurationExtensions`.
- `Microsoft.Data.SqlClient` 8.0.0 depends on `Microsoft.Bcl.Cryptography`, `Microsoft.Extensions.Caching.Memory`, `System.Configuration.ConfigurationManager`, `System.Security.Cryptography.Pkcs` and `System.Threading.RateLimiting` at 10.0.15, on `Microsoft.SqlServer.Server`, and on its own `Extensions.Abstractions`, `Internal.Logging` and `SNI.runtime` packages. `Azure.Identity` is no longer in the graph.
- RabbitMQ.Client 7.0.0 has `PublishException` with `IsReturn`. Version 7.3.1 also has `PublishReturnException` and the tracing option types named in PR-13.
- `dotnet sln add` and `dotnet sln migrate` behaved as sections 5 and 7 describe.
- Latest versions on 2026-12-19 of packages that are not referenced yet: `OpenTelemetry.Api`, `OpenTelemetry.Extensions.Hosting` and `OpenTelemetry.Instrumentation.SqlClient` 1.22.0; `RabbitMQ.Client.OpenTelemetry` only as 1.0.0-rc.4; `dbup-core` 6.1.1 and `dbup-sqlserver` 7.2.0.

## Appendix B: reproduction scenarios and starting files

The defects were reproduced with a small console program against the public API. It registered `AddLogging()` and `AddDomain(configuration)`, and then hand-written fakes for `IAggregateUnitOfWork`, `IAggregateStoreReadRepository` and `IDomainEventPublisher`, which replace the real registrations because they come later. It took the dependency injection container and in-memory configuration from the ASP.NET Core shared framework. Its sample aggregate was like the `Order` printed below. It also had a method that changes state without raising an event (R1) and a value kept in a private field (R4). The program is not in the repository.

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
stored state    {"Customer":"customer-1","Lines":["sku-1"],"LatestSequence":{"Value":1},"AggregateId":{"Value":"<guid>"},"AggregateType":{"Value":"order-aggregate"}}
outbox payload  {"DomainEvent":{"OrderId":"<guid>","Customer":"customer-1","Type":{"Value":"OrderCreated"}},"EventMetadata":{"Sequence":{"Value":0},"EventDate":{"Value":"<timestamp>"}}}
wire message    {"Message":{"OrderId":"<guid>","Customer":"customer-1","Type":{"Value":"OrderCreated"}},"Metadata":{"Sequence":0,"Timestamp":"<timestamp>"}}
```

PR-03 pins the first two shapes in unit tests, and PR-04 the third against the broker.

### Starting files for PR-01 and PR-03

Each block below is one file, printed as it was built, tested, checked by the formatter and reviewed (Appendix A). Its path stands above it. The first file belongs to PR-01, the others to PR-03. `IAggregateStoreReadRepository` needs no `using` because it is in the global namespace (STR-02).

`.editorconfig`

```ini
root = true

# General settings for all files
[*]
charset = utf-8
end_of_line = lf
insert_final_newline = true
trim_trailing_whitespace = true

# C# files (.cs)
[*.cs]
indent_style = space
indent_size = 4
tab_width = 4
max_line_length = 130

# Organize usings
dotnet_separate_import_directive_groups = false
dotnet_sort_system_directives_first = true
csharp_using_directive_placement = outside_namespace:suggestion

csharp_style_namespace_declarations = file_scoped:suggestion

# 'var' preferences
csharp_style_var_for_built_in_types = true:suggestion
csharp_style_var_when_type_is_apparent = true:suggestion
csharp_style_var_elsewhere = true:suggestion

# Expression-bodied members
csharp_style_expression_bodied_accessors = true:suggestion
csharp_style_expression_bodied_constructors = true:suggestion
csharp_style_expression_bodied_indexers = true:suggestion
csharp_style_expression_bodied_lambdas = true:suggestion
csharp_style_expression_bodied_local_functions = true:suggestion
csharp_style_expression_bodied_methods = true:suggestion
csharp_style_expression_bodied_operators = true:suggestion
csharp_style_expression_bodied_properties = true:suggestion
```

`tests/Domain.Tests.Shared/Domain.Tests.Shared.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <IsPackable>false</IsPackable>
  </PropertyGroup>

  <ItemGroup>
    <FrameworkReference Include="Microsoft.AspNetCore.App" />
  </ItemGroup>

  <ItemGroup>
    <PackageReference Include="AutoFixture.AutoNSubstitute" Version="4.18.1" />
    <PackageReference Include="AutoFixture.Xunit3" Version="4.19.0" />
    <PackageReference Include="NSubstitute" Version="5.3.0" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\..\src\Domain.DependencyInjection\Domain.DependencyInjection.csproj" />
  </ItemGroup>

</Project>
```

`tests/Domain.Tests.Shared/OrderId.cs`

```csharp
using Domain.Abstractions.ValueObjects;

namespace Domain.Tests.Shared;

public sealed record OrderId : BaseAggregateId
{
    public OrderId(Guid value) : base(value) { }
}
```

`tests/Domain.Tests.Shared/OrderEvents.cs`

```csharp
using Domain.Abstractions;
using Domain.Abstractions.ValueObjects;

namespace Domain.Tests.Shared;

public sealed record OrderCreated : IDomainEvent
{
    public const string TypeName = "OrderCreated";

    public required Guid OrderId { get; init; }

    public required string Customer { get; init; }

    public EventType Type => TypeName;
}

public sealed record OrderLineAdded : IDomainEvent
{
    public const string TypeName = "OrderLineAdded";

    public required string Sku { get; init; }

    public EventType Type => TypeName;
}
```

`tests/Domain.Tests.Shared/Order.cs`

```csharp
using Domain.Abstractions;

namespace Domain.Tests.Shared;

public sealed class Order : AggregateRoot<OrderId>
{
    private readonly List<string> _lines = [];

    public Order() { }

    public Order(OrderId id, string aggregateType) : base(id, aggregateType) { }

    public string? Customer { get; private set; }

    public IReadOnlyCollection<string> Lines => _lines;

    public void Create(string customer)
    {
        Customer = customer;
        AddEvent(new OrderCreated { OrderId = AggregateId, Customer = customer });
    }

    public void AddLine(string sku)
    {
        _lines.Add(sku);
        AddEvent(new OrderLineAdded { Sku = sku });
    }
}
```

`tests/Domain.Tests.Shared/AutoMoqDataAttribute.cs`

```csharp
using AutoFixture;
using AutoFixture.AutoNSubstitute;
using AutoFixture.Xunit3;

namespace Domain.Tests.Shared;

public sealed class AutoMoqDataAttribute() : AutoDataAttribute(CreateFixture)
{
    internal static IFixture CreateFixture() =>
        new Fixture().Customize(
            new CompositeCustomization(new AutoNSubstituteCustomization { ConfigureMembers = true }, new DomainCustomization()));
}
```

`tests/Domain.Tests.Shared/InlineAutoMoqDataAttribute.cs`

```csharp
using AutoFixture.Xunit3;

namespace Domain.Tests.Shared;

public sealed class InlineAutoMoqDataAttribute(params object?[] values)
    : InlineAutoDataAttribute(AutoMoqDataAttribute.CreateFixture, values);
```

`tests/Domain.Tests.Shared/DomainCustomization.cs`

```csharp
using AutoFixture;
using Domain.Abstractions;
using Domain.DependencyInjection.Extensions;
using Domain.Messaging.Abstractions;
using Domain.Persistence.Abstractions;
using Domain.Tests.Shared.SpecimenBuilders;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Domain.Tests.Shared;

public sealed class DomainCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Customizations.Add(new OrderSpecimenBuilder());
        fixture.Register(() => BuildServices(fixture).GetRequiredService<IAggregateDispatcher>());
        fixture.Register(() => BuildServices(fixture).GetRequiredService<IAggregateReader<Order, OrderId>>());
    }

    private static ServiceProvider BuildServices(IFixture fixture)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDomain(new ConfigurationBuilder().Build());
        services.Replace(ServiceDescriptor.Singleton(fixture.Create<IAggregateUnitOfWork>()));
        services.Replace(ServiceDescriptor.Singleton(fixture.Create<IDomainEventPublisher>()));
        services.Replace(ServiceDescriptor.Singleton(fixture.Create<IAggregateStoreReadRepository>()));
        return services.BuildServiceProvider();
    }
}
```

`tests/Domain.Tests.Shared/SpecimenBuilders/OrderSpecimenBuilder.cs`

```csharp
using AutoFixture.Kernel;

namespace Domain.Tests.Shared.SpecimenBuilders;

public sealed class OrderSpecimenBuilder : ISpecimenBuilder
{
    public object Create(object request, ISpecimenContext context) =>
        request is Type type && type == typeof(Order)
            ? new Order((OrderId)context.Resolve(typeof(OrderId)), nameof(Order))
            : new NoSpecimen();
}
```

`tests/Domain.UnitTests/Domain.UnitTests.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <IsPackable>false</IsPackable>
    <IsTestProject>true</IsTestProject>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="coverlet.collector" Version="10.1.1" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.13.0" />
    <PackageReference Include="xunit.runner.visualstudio" Version="4.0.2" />
    <PackageReference Include="xunit.v3" Version="4.0.4" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\..\src\Domain.Persistence.MsSql.DbUp\Domain.Persistence.MsSql.DbUp.csproj" />
    <ProjectReference Include="..\Domain.Tests.Shared\Domain.Tests.Shared.csproj" />
  </ItemGroup>

  <ItemGroup>
    <Using Include="Xunit" />
  </ItemGroup>

</Project>
```

`tests/Domain.UnitTests/AssemblyAttributes.cs`

```csharp
[assembly: CaptureConsole]
```

One test class as a pattern. It covers behaviours 3 to 6 of PR-03.

`tests/Domain.UnitTests/AggregateDispatcher_Should.cs`

```csharp
using System.Text.Json;
using AutoFixture.Xunit3;
using Domain.Abstractions;
using Domain.Messaging.Abstractions;
using Domain.Persistence.Abstractions;
using Domain.Tests.Shared;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Domain.UnitTests;

public sealed class AggregateDispatcher_Should
{
    [Theory]
    [AutoMoqData]
    public async Task Dispatch_AggregateWithEvents_SavesOneEntryAndOneRowPerEvent(
        [Frozen] IAggregateUnitOfWork unitOfWork,
        Order order,
        string customer,
        string sku,
        IAggregateDispatcher sut)
    {
        // Arrange
        AggregateStoreEntry? entry = null;
        List<UnpublishedEvent> rows = [];
        await unitOfWork.DoWork(
            Arg.Do<AggregateStoreEntry>(saved => entry = saved),
            Arg.Do<IEnumerable<UnpublishedEvent>>(saved => rows = [.. saved]));
        order.Create(customer);
        order.AddLine(sku);
        var raisedAt = order.UncommittedEvents.Select(raised => raised.EventMetadata.EventDate.Value).ToList();

        // Act
        await sut.Dispatch(order);

        // Assert
        Assert.NotNull(entry);
        Assert.Equal(order.AggregateId.Value, entry.AggregateId);
        Assert.Equal(nameof(Order), entry.AggregateType);
        Assert.Equal(1, entry.LastDomainEventSequence);
        Assert.Equal([0, 1], rows.Select(row => row.Sequence));
        Assert.Equal(raisedAt, rows.Select(row => row.Timestamp));
        Assert.Equal([OrderCreated.TypeName, OrderLineAdded.TypeName], rows.Select(row => row.EventType));
        Assert.All(rows, row => Assert.Equal((order.AggregateId.Value, nameof(Order)), (row.AggregateId, row.AggregateType)));
    }

    [Theory]
    [AutoMoqData]
    public async Task Dispatch_AggregateWithEvents_StoresItsStateAsJson(
        [Frozen] IAggregateUnitOfWork unitOfWork,
        Order order,
        string customer,
        string sku,
        IAggregateDispatcher sut)
    {
        // Arrange
        AggregateStoreEntry? entry = null;
        await unitOfWork.DoWork(Arg.Do<AggregateStoreEntry>(saved => entry = saved), Arg.Any<IEnumerable<UnpublishedEvent>>());
        order.Create(customer);
        order.AddLine(sku);
        var expected = JsonSerializer.Serialize(
            new
            {
                Customer = customer,
                Lines = new[] { sku },
                LatestSequence = new { Value = 1 },
                AggregateId = new { Value = order.AggregateId.Value },
                AggregateType = new { Value = nameof(Order) }
            });

        // Act
        await sut.Dispatch(order);

        // Assert
        Assert.NotNull(entry);
        Assert.Equal(expected, entry.AggregateState);
    }

    [Theory]
    [AutoMoqData]
    public async Task Dispatch_AggregateWithOneEvent_StoresTheEventAsJson(
        [Frozen] IAggregateUnitOfWork unitOfWork,
        Order order,
        string customer,
        IAggregateDispatcher sut)
    {
        // Arrange
        List<UnpublishedEvent> rows = [];
        await unitOfWork.DoWork(
            Arg.Any<AggregateStoreEntry>(),
            Arg.Do<IEnumerable<UnpublishedEvent>>(saved => rows = [.. saved]));
        order.Create(customer);
        var raised = order.UncommittedEvents.Single();
        var expected = JsonSerializer.Serialize(
            new
            {
                DomainEvent = new
                {
                    OrderId = order.AggregateId.Value,
                    Customer = customer,
                    Type = new { Value = OrderCreated.TypeName }
                },
                EventMetadata = new
                {
                    Sequence = new { Value = 0 },
                    EventDate = new { Value = raised.EventMetadata.EventDate.Value }
                }
            });

        // Act
        await sut.Dispatch(order);

        // Assert
        Assert.Equal(expected, Assert.Single(rows).Payload);
    }

    [Theory]
    [AutoMoqData]
    public async Task Dispatch_AggregateWithEvents_PublishesThemInOrderAfterSaving(
        [Frozen] IAggregateUnitOfWork unitOfWork,
        [Frozen] IDomainEventPublisher publisher,
        Order order,
        string customer,
        string sku,
        IAggregateDispatcher sut)
    {
        // Arrange
        order.Create(customer);
        order.AddLine(sku);

        // Act
        await sut.Dispatch(order);

        // Assert
        Received.InOrder(() =>
        {
            unitOfWork.DoWork(Arg.Any<AggregateStoreEntry>(), Arg.Any<IEnumerable<UnpublishedEvent>>());
            publisher.Publish(
                nameof(Order),
                OrderCreated.TypeName,
                Arg.Any<Envelope<IDomainEvent>>(),
                Arg.Any<CancellationToken>());
            publisher.Publish(
                nameof(Order),
                OrderLineAdded.TypeName,
                Arg.Any<Envelope<IDomainEvent>>(),
                Arg.Any<CancellationToken>());
        });
    }

    [Theory]
    [AutoMoqData]
    public async Task Dispatch_SavingFails_PublishesNothing(
        [Frozen] IAggregateUnitOfWork unitOfWork,
        [Frozen] IDomainEventPublisher publisher,
        Order order,
        string customer,
        InvalidOperationException failure,
        IAggregateDispatcher sut)
    {
        // Arrange
        unitOfWork.DoWork(Arg.Any<AggregateStoreEntry>(), Arg.Any<IEnumerable<UnpublishedEvent>>()).ThrowsAsync(failure);
        order.Create(customer);

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.Dispatch(order));

        // Assert
        Assert.Empty(publisher.ReceivedCalls());
    }

    [Theory]
    [AutoMoqData]
    public async Task Dispatch_AggregateWithOneEvent_PublishesTheEventWithItsSequenceAndTimestamp(
        [Frozen] IDomainEventPublisher publisher,
        Order order,
        string customer,
        IAggregateDispatcher sut)
    {
        // Arrange
        List<Envelope<IDomainEvent>> envelopes = [];
        await publisher.Publish(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Do<Envelope<IDomainEvent>>(envelopes.Add),
            Arg.Any<CancellationToken>());
        order.Create(customer);
        var raised = order.UncommittedEvents.Single();

        // Act
        await sut.Dispatch(order);

        // Assert
        var envelope = Assert.Single(envelopes);
        Assert.Same(raised.DomainEvent, envelope.Message);
        Assert.Equal(0, envelope.Metadata.Sequence);
        Assert.Equal(raised.EventMetadata.EventDate.Value, envelope.Metadata.Timestamp);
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
