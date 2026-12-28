# Training baseline verification

## Scope

The fork starts from Smartstore 6.4.0 at `fc75d481` with training notices at `3f64b592`. Keep the storefront local and use the included sample data. No application features, migrations or test cases were added or removed.

- `global.json` selects the newest stable .NET 10 feature band installed, starting at 10.0.100. This keeps participants on major version 10 while allowing SDK servicing updates. It does not enforce identical SDK patches.
- The topic grid uses a Razor comment to avoid RZ2009. Module projects build the existing .NET 10 helper from source before running it. The old bundled .NET 9 executable stays unused. No runtime roll-forward variable is required.
- The web build orders SQLite before provider collection. MSBuild now enumerates binaries at target execution time. Evaluating the wildcard at project load missed the DLLs on first builds. The existing module and provider deployment paths remain in use.
- `training.cs` is a .NET 10 file-based CLI. It runs the Debug assembly from the web root on IPv4 loopback, writes a one-use install model, requests the built-in installer, checks its JSON result, removes the local installer input and waits for shutdown before starting the store. Development mode keeps the model unless the launcher removes it.
- Credentials are generated locally. Unix files are user-only and Windows uses inherited permissions. Use a private checkout. The existing App_Data ignore rule covers the database, credentials, logs, keys and backups. An interrupted install can leave sensitive files behind. The launcher refuses to overwrite partial state.
- Reset moves the whole default tenant, including media, and the login file to a unique backup before reseeding. It requires a training login file, settings and database. Use a dedicated clone and stop the store first.

## Clean-checkout results

Tested Windows x64 with an isolated SDK 10.0.405 and runtime 10.0.16. A fresh Git worktree reused a populated NuGet cache and had no existing build output, tenant or database. No additional database service or .NET 9 runtime was used. macOS, Apple Silicon and Linux were not run for this revision. The output contained the osx-arm64 native SQLite library.

| Check | Observed |
| --- | --- |
| Restore and Debug build via setup | 0 errors, 348 repeated NU1902 and NU1903 warnings |
| First install | 119 SQLite tables, 69 products, 24 categories |
| Browser endpoints | HTTP 200 for the storefront and authenticated administration dashboard |
| Stop and run | Database creation time unchanged, same login worked |
| Reset | Backup contained the previous database, password changed, counts matched and new login worked |
| Repository hygiene | Clean Git status after reset. No generated tenant or login files tracked |
| `dotnet test Smartstore.sln --no-build -m:4` | 690 library, 270 core and 5 web passes. Zero failures and one skipped core case |

The same valid-number case in `Can_check_VAT_number` was skipped before and after dependency maintenance. It calls an external VAT service and warns when the service returns an exception. The exact reason for the skip was not confirmed. Smartstore.Test.Common supplies helpers and has no runnable tests. No tests were changed.

To repeat, follow the README setup, sign in at `/admin`, stop and use `run` to verify persistence. Stop again and use `reset` to verify a fresh login and catalog. Stop before running `test` and the audit below.

## Dependency maintenance

Run `dotnet list Smartstore.sln package --include-transitive --vulnerable --no-restore` after building. NuGet advisory results change over time. No warning filters were added.

| Component | Change |
| --- | --- |
| HTML parsing | AngleSharp 1.11.4, AngleSharp.Css 1.6.2 and stable HtmlSanitizer 9.2.1039 |
| Database drivers | SQLitePCLRaw.lib.e_sqlite3 3.53.3 in both deployments and MySqlConnector 2.6.2 in the existing optional provider |
| XML and PKCS | 10.0.16 references in the affected dependency graphs, including separate provider and test package files |
| Build tooling | Explicit YamlDotNet 18.1.2 for the NUKE project. Only the .NET CLI training path was exercised. |

**Remaining risk** — SixLabors.ImageSharp 3.1.12 is the latest 3.x version found during validation. Moving to 4.x requires a separate compatibility and licensing review with ImageSharp.Drawing. Treat untrusted image processing as unsafe. Do not expose the store or import external media. The audit reported four high and two moderate advisories, repeated across projects.

- High — [j3p4](https://github.com/advisories/GHSA-j3p4-wp97-rph4), [j9gm](https://github.com/advisories/GHSA-j9gm-c75j-xc9q), [jjfr](https://github.com/advisories/GHSA-jjfr-hcj7-qf5w), [v76p](https://github.com/advisories/GHSA-v76p-62qx-wwq2)
- Moderate — [gwg2](https://github.com/advisories/GHSA-gwg2-r3hj-4w44), [wmxv](https://github.com/advisories/GHSA-wmxv-xphr-5c9g)
