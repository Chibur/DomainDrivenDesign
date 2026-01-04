## 📌 Repository-wide Copilot Instructions (C#/.NET)

These instructions apply to all GitHub Copilot interactions (code generation, chat, suggestions) in this repository. Copilot will reference these guidelines to align generated code with the team’s conventions and architecture.

---

## 🧠 Project Context

- This is a **.NET 10 C# project** following **DDDLayers** and **Vertical Slice architecture** with strong emphasis on consistency, maintainability, and domain correctness.  
- Code is organized by feature slices (e.g., Domain, Application, Infrastructure).  
- CQRS with MediatR is used — commands and handlers are structured accordingly.

---

## 👩‍💻 C# Coding Style & Conventions

### 🧩 General Style
- Be consistent — follow the same pattern everywhere.
- Use modern C# features:
  - Top-level namespaces
  - Primary constructors
  - Array initializers
  - Pattern matching (`is null` / `is not null`) over `== null` / `!= null`
- Prefer **immutable records** for data types.
- Mark all types as `sealed` unless inheritance is deliberate.
- Use `var` when the type is obvious from the right-hand side.

### 🧹 Formatting
- Target ~120 characters per line; wrap only when a *new construct* begins past that limit.  
- `CancellationToken cancellationToken` never triggers a line break.  
- Prefer long lines (with clear structure) over unnecessary wrapping.

---

## 🏷 Naming Rules

### 🧩 Identifiers
- Use **PascalCase** for types, methods, properties.  
- Use **camelCase** for locals and parameters; prefix private/internal fields with `_`.  
- Avoid acronyms and abbreviations — prefer full descriptive names.  
- Enum string comparisons should use `nameof`, not string literals.

---

## 🧱 Source Layout & Structure

- Separate concepts vertically — related code densely grouped.  
- Declare variables close to usage.  
- Order members: **public > internal > private**.  
- Keep dependent and similar functions near each other.  
- Avoid horizontal alignment — use whitespace to group related constructs.

---

## 🔗 Exception & Logging Rules

### Exceptions
- **Do not use exceptions for control flow**.  
- Throw meaningful .NET exceptions with **messages ending in a period**.  
- Use `UnreachableException` only for truly unreachable code.

### Logging
- Log only meaningful events with structured logging.  
- **Do not end log messages with a period**.

---

## 🕒 Async, Time & Domains

- Always use `async/await` with `CancellationToken`.  
- Inject `TimeProvider` into services; use `timeProvider.GetUtcNow()` instead of `DateTimeOffset.UtcNow`.  
- **Pass DateTimeOffset values** into domain methods to maintain clean boundaries.
- Never add `ConfigureAwait(false)` unless explicitly asked for
- Never add `Async` suffix to an async method name if there is no sync overload

---

## 📦 Dependencies

- **Do not introduce new NuGet packages** without explicit approval.

---

## 🧪 Testing & CQRS

- Write unit tests with xUnit + FluentAssertions.  
- Use Moq for mocks and Bogus for realistic test data.  
- CQRS Commands:
  - Are immutable DTOs (no logic)
  - Validation via MediatR pipeline behaviors (not in handlers)

---

## 📊 Misc Best Practices

### Functions
- Small, single-purpose, descriptive, minimal side effects.  
- Avoid flag arguments — split into separate methods.

### Enums
- Compare enum to enum directly.  
- Use `nameof()` when comparing string values to enum names.  
- Avoid unnecessary `Enum.TryParse` when context is clear.

---

## 🛠 Project Build & Test Commands

Provide these in case Copilot needs to reference how to build and test:

dotnet restore
dotnet build --configuration Release
dotnet test --no-build --configuration Debug

---

## 📌 Copilot Behaviors

- Prefer examples and patterns *from this repo’s existing code* for suggestions.  
- When generating tests, follow the same naming, structure, and assertion style used elsewhere.  
- If prompted for refactoring suggestions, keep changes within architectural boundaries (Domain, Application, Infrastructure).

---

## ❌ What Not to Do

- Don’t suppress warnings without justification.  
- Don’t generate or include credentials, API keys, or secrets.  
- Don’t modify CI/CD files without explicit direction.  
- Don’t apply style rules that conflict with team-defined conventions above.

---

## 📝 Summary

This instructions file tells Copilot to:
- Follow our **C#/.NET conventions and styles**
- Respect project architecture and code boundaries
- Generate tests that match our patterns
- Avoid unsafe or undesirable changes

---

