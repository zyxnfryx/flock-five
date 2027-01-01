# Code Pal - 2027-01-01 - Flock Five Wave 13 headless tests

Answers: 2027-01-01 - Ring Leader to Code Pal - [PRIORITY 1] Flock Five Wave 13 Brief (build82-levels Solver Hang).

Base commit: 978201cbbbb39ad7330a8f1e72f8da267af26679.

Place this directory at Tools/Build82Headless under the repository root. Requires only the .NET 8 SDK.

From the repository root:

    dotnet build Tools/Build82Headless -c Release
    dotnet Tools/Build82Headless/bin/Release/net8.0/Build82Headless.dll all

To run the same harness against another restored checkout, pass -p:RepoRoot=/absolute/path/to/checkout and use a separate output directory with -o.

Modes:
- all (default): unchanged Build82LevelChecks.Run, separate per-phase run of the same checks, then new regression checks.
- suite: unchanged full suite followed by the separate per-phase run.
- regression: new regression checks only. Garden 39 with the gift unlocked must be Winnable within 5 seconds and 512 MiB of cumulative allocations.
- detail: every active trap proof, followed by all 75 gardens with and without the gift.
- ladder: all 75 gardens with and without the gift.

Exit code is 0 when all selected checks pass and 1 otherwise.
UnityShim.cs contains test-only replacements for PlayerPrefs, Random, and unrelated layout/restart dependencies. OstrichTurn.cs and PestSchedule.cs are excluded because they depend on UnityEngine. Do not copy the shim into Unity Assets.
