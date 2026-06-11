# web

The UI workspace — the front-end of the Unity-agent platform, developed on its
own so the interface can evolve independently of the orchestrator's spine.

**Morph** is the first library here (a Blazor WASM transition/animation engine),
but this repo's subject is the *overall UI*: the design system, shell, and
component libraries land alongside it as the product grows.

## Layout

```
src/        shipping libraries — one folder per package
  Morph/      the transition/animation engine  (see src/Morph/README.md)
samples/    runnable demo / showcase hosts
  Morph.Demo/ the Morph showcase  (dotnet watch → http://localhost:5210)
tests/      test projects
  Morph.Tests/
spikes/     throwaway experiments + findings
docs/       planning + design notes, grouped by package
artifacts/  ALL build output (bin/obj/publish) — gitignored, single sink
```

`src/` = libraries, `samples/` = apps, `spikes/` = experiments, `docs/` =
thinking. A new UI package is a new `src/<Name>/` folder, not a reshuffle.

## Build & run

```
dotnet build Web.slnx
dotnet test  Web.slnx
dotnet watch --project samples/Morph.Demo    # showcase on :5210, hot reload
```

All build conventions (net10.0, nullable, warnings-as-errors) and the single
`/artifacts` output sink live in `Directory.Build.props`.
