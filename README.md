# Amafu (`amafu`)

Amafu finds locally synchronized cloud-storage roots and writes the shared
`~/.config/RAIkeep.json5` configuration used by RAIkeep command-line tools. It
can also create stable shortcuts under `~/.CloudStorage/`, avoiding vendor-managed
macOS paths such as `~/Library/CloudStorage/GoogleDrive-…/My Drive/`.

Cloud detection is supported on macOS and Linux. Commands do not move cloud data.

## Amafu v5.1.0

Amafu v5.1.0 is aligned with the RAIkeep synchronized 5.1.0 line, with coordination tag v5.1.0. It supports .NET 10 and .NET 11 frameworks with native macOS binaries requiring minimum macOS 14.0.

Latest release notes: [Amafu 5.1.0 release notes](https://github.com/Burkhardt/RAIkeep/blob/main/doc/releases/v5.x/Amafu_RELEASE_NOTES_5.x.md#510).

## Previous Versions

For release notes and changelogs of earlier releases, see the [Amafu 4.x Release Notes](https://github.com/Burkhardt/RAIkeep/blob/main/doc/releases/v4.x/Amafu_RELEASE_NOTES_4.x.md).

## Installation

### Choosing an Amafu installation

| Host | Installation | Requirements |
| --- | --- | --- |
| macOS 15+ (Intel or Apple silicon), Ubuntu/Linux, Windows 11 or Server | .NET 11 tool | SDK 11 and runtime 11 for installation and execution |
| macOS 14 Sonoma, Ventura on Intel (fleet exception), or .NET 10-pinned hosts | .NET 10 tool | SDK 10 and runtime 10. Idwala is a fleet compatibility case, outside the current [Microsoft macOS support matrix](https://learn.microsoft.com/en-us/dotnet/core/install/macos). |
| Native macOS release, both `osx-arm64` and `osx-x64` | NativeAOT | macOS 14.0 minimum, no .NET installation |
| Native Linux x64 or arm64 and Windows x64 | Matching release asset | No .NET installation. Use the shell installer only on Linux or macOS. |

This exception applies to standalone Amafu. The other RAIkeep v5 .NET tools still require .NET 11.
Windows supports configuration queries. Automatic root discovery targets macOS and Linux/WSL.

For macOS 14, use the managed .NET 10 tool or the native binary. The native
deployment minimum is distinct from Microsoft's supported SDK combinations.

**Ventura warning.** Keep the working .NET 10 installation. Do not unpack
.NET 11 SDK or runtime tarballs into `/usr/local/share/dotnet` on macOS 13.
On Idwala, libraries built for macOS 14 aborted in dyld on
`_swift_getTypeByMangledNameInContext2` before the CLI could select a tool.
If affected, restore a clean, isolated .NET 10 installation and verify the
selected executable with `command -v dotnet` and `dotnet --info`.

#### Managed installation on either SDK

Install the matching [SDK](https://dotnet.microsoft.com/download/dotnet) first.
Check that the SDK and Microsoft.NETCore.App major versions match the chosen
row. On a .NET 10-only host the tool selects `tools/net10.0/any` automatically.
On .NET 11 the same package supplies `tools/net11.0/any`.
Choose the install or update command as appropriate.

```sh
dotnet --version
dotnet --list-runtimes
dotnet tool install -g Amafu --version 5.1.0
# For an existing installation use this instead
dotnet tool update -g Amafu --version 5.1.0
```

On Unix add `$HOME/.dotnet/tools` to PATH. From a RAIkeep checkout the equivalent
installer choices are `bash scripts/InstallAmafu.sh global 5.1.0`,
`sudo bash scripts/InstallAmafu.sh system 5.1.0` and
`sudo bash scripts/InstallAmafu.sh native 5.1.0`. Pick one. System and native
both install into `/usr/local/bin`. Run Amafu as the ordinary user.

```sh
amafu --version
amafu detect --json
# On an already configured host
amafu list cloud all
amafu reconcile
```

**Homebrew on Apple silicon.** For a Homebrew formula install, verify the
actual runtime root before registering it. A cask can use a different directory.

```sh
export DOTNET_ROOT="$(brew --prefix dotnet)/libexec"
"$DOTNET_ROOT/dotnet" --list-runtimes
export PATH="$DOTNET_ROOT:$HOME/.dotnet/tools:$PATH"
```

For hosts using that verified arm64 root, `/etc/dotnet/install_location_arm64`
should contain its absolute path on one line. Inspect any existing value before
changing it. Non-login SSH commands and launchd jobs may skip shell startup
files. Supply the absolute `DOTNET_ROOT` and PATH in the SSH command or the
job’s `EnvironmentVariables` and verify `amafu --version` in that context.

#### External SyncRootMedia

Confirm the volume is mounted. Create the shortcut only if its name is free.
Inspect any existing link, including a dangling link, before proceeding.

```sh
mkdir -p "$HOME/.CloudStorage"
test -d /Volumes/8TBRAID1/SyncRootMedia && ln -s /Volumes/8TBRAID1/SyncRootMedia "$HOME/.CloudStorage/SyncRootMedia"
amafu detect --json
amafu init --dry-run --create-links
# New configuration only
amafu init --create-links
# For an existing configuration instead, preview and then apply
amafu reconcile
amafu reconcile --apply
```

Valid shortcuts take precedence over configured and standard roots. Discovery
checks macOS Library/CloudStorage, home ServerData and shared ServerData,
or home ServerData and /srv/ServerData on Linux/WSL. SyncRootData and
SyncRootMedia lead the order. On init they supply LiveDataCloud and
LiveMediaCloud. DropboxData and DropboxMedia supply TestDataCloud and
TestMediaCloud. The legacy Dropbox alias qualifies for test data only when
its target is a DropboxData folder. Personal vendor drives imply no roles.

Reconciliation preserves explicit assignments and fills missing live roles.
It leaves missing test roles unset on existing hosts. Detection JSON includes
all four keys with null for unassigned roles, plus aliases and warnings.

### Published release installer shortcuts

For Ventura use the managed .NET 10 instructions above.
The installer handles **Amafu only**. Pass the release number explicitly so the
installed command is reproducible.

#### Native binary, without .NET

Installs the matching macOS or Linux native release binary in `/usr/local/bin`.
It requires `curl`, `unzip`, and administrator permission.

```bash
curl -fsSL https://raw.githubusercontent.com/Burkhardt/RAIkeep/main/scripts/InstallAmafu.sh | sudo bash -s -- native 5.1.0
```

#### .NET global tool

Installs the Amafu tool for the current user in the normal .NET global-tools
location. Use this when that directory is already on your `PATH`.

```bash
curl -fsSL https://raw.githubusercontent.com/Burkhardt/RAIkeep/main/scripts/InstallAmafu.sh | bash -s -- global 5.1.0
```

#### .NET tool in `/usr/local/bin`

Installs the Amafu tool in `/usr/local/bin`, avoiding a per-user tool directory
on `PATH`. It requires .NET and administrator permission.

```bash
curl -fsSL https://raw.githubusercontent.com/Burkhardt/RAIkeep/main/scripts/InstallAmafu.sh | sudo bash -s -- system 5.1.0
```

Do not run `amafu` itself with `sudo`; it should use the ordinary user's cloud
folders and configuration.

## Commands

### `detect`

Inspect the cloud roots Amafu finds without changing the machine:

```bash
amafu detect
```

On Ubuntu, preview the mounted roots as JSON without writing anything:

```bash
amafu detect --json --dry-run
```

Use `--json` when another program needs the result. With more than one personal
OneDrive root, select one deterministically for this run:

```bash
amafu detect --onedrive-personal 'OneDrive-Personal(2)' --json
```

### `list`

Read selected settings from the current user's `~/.config/RAIkeep.json5`:

```bash
amafu list temp
amafu list backup
amafu list order all
amafu list cloud all
amafu list observer all
```

Named lookups print just a value and a newline, without colors or labels:

```bash
amafu list test
amafu list live
amafu list cloud test
amafu list cloud live
amafu list cloud OneDrive
amafu list order OneDrive
amafu list observer Mzansi
```

`list test` and `list live` alias `list test-data` and `list live-data`. Use
`list test-media` and `list live-media` for media. Insert `cloud` after `list`
to print paths. A missing role returns exit code 4 with empty stdout.
Live data lookup retains CR099 fallback to LiveCloud and then DefaultCloudOrder.
Test data requires explicit TestDataCloud. Legacy TestCloud is ignored.

Paths are absolute with `~` expanded and a trailing directory separator. Order
positions start at 1; a provider absent from `DefaultCloudOrder` returns `0`,
even if it has a configured cloud path. Observer lookups return the configured
SSH target without connecting to it.

Collection output uses the shared provider glyphs and colors. Cloud tables use
the provider glyph and name at the left margin, followed by a newline and one
tab before the double-quoted path. Observer tables use space-aligned columns. Redirected output
and `NO_COLOR` disable ANSI colors; scalar output is always undecorated.

Use selector-specific help, for example `amafu list order -h`. The top-level
`amafu list all` is rejected. Queries do not create directories, change the
configuration, probe providers, or connect to observers. A missing or malformed
configuration produces an error; use `amafu init` to create an initial file.

### `init`

For a new machine, create clean shortcuts and the initial configuration:

```bash
amafu init --create-links
```

Preview the exact result first with `--dry-run`. `init` preserves an existing
configuration unless `--force` is supplied.

### `reconcile`

For an existing configuration, preview additional detected roots and any move
to shortcut paths:

```bash
amafu reconcile
```

Apply the preview only after review:

```bash
amafu reconcile --apply
```

Amafu creates a backup before changing an existing configuration. It does not
move or delete provider data.

## Terminal Font

The `amafu` help screen uses Nerd Font glyphs. The tested choice for Blink on
iPadOS is the [JetBrains Mono Nerd Font stylesheet](https://github.com/blinksh/patched-fonts/blob/main/Jet%20Brains%20Mono%20Nerd%20Font.css). The [terminal font guide](https://github.com/Burkhardt/RAIkeep/blob/main/doc/TERMINAL_FONTS.md) also covers macOS and Ubuntu.
