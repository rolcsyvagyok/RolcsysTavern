# Cloud sessions (no Windows)

Read this only in a cloud session. Desktop app sessions on the owner's PC use `DEVELOPMENT.md`.

## Build check

The real build is `build.bat` on Windows. In the cloud a compile-only check is used:

```
/tmp/claude-0/pwsh/pwsh -NoProfile -File tools/checkbuild/compile.ps1 "<repo>/src;<repo>/tools/checkbuild/stubs"
```

It needs (rebuild in a new session; they live in /tmp): PowerShell 7.4.6 for Linux in `/tmp/claude-0/pwsh`
(provides Roslyn), and the PowerShell 7.4.6 **win-x64** zip unpacked in `/tmp/claude-0/pwshwin` (WPF reference
assemblies), both from github.com/PowerShell/PowerShell releases. XAML `x:Name` fields must be added by hand to
`tools/checkbuild/stubs/LeaderBoardPanel.g.cs` when the XAML gets a new name. Expect "errors: 0".

## Release (only on "release")

1. Bump `<Version>` in `RolcsysTavern.csproj`, add a `## x.y.z` section at the top of `CHANGELOG.md`, commit
   (trailer: `Co-Authored-By` + `Claude-Session` lines).
2. `git fetch origin && git bundle create tavern-update.bundle origin/main..main`
3. Send the bundle to the owner and write it to `C:\RolcsysTavern\tavern-update.bundle` (device_commit_files, force).
4. `release-watcher.bat` on the PC (stops after 5 h; `release.bat` = one run) pushes and tags; GitHub Actions builds
   the release. Check with `git ls-remote origin refs/tags/vX.Y.Z`, then `git fetch`.
   Not picked up: read `C:\RolcsysTavern\watcher-log.txt`, ask the owner to start `release-watcher.bat`.
