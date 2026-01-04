# Build & Test Commands

## .NET Build
```bash
dotnet restore
dotnet build --configuration Release
```

## Tests
```bash
dotnet test --no-build --configuration Debug
```

## Validation
- All tests must pass before merging.
- Code generation must include corresponding unit tests.
