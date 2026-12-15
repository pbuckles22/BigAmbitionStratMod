# Local DLL vault (gitignored)

This folder is created by `script/Archive-Dll.ps1` after a Release install. It is
**not** tracked by git. Contents:

- `<PublicVersion>+<compile>/ChaoticCEO.dll` — archived mod binary
- `<PublicVersion>+<compile>/manifest.json` — sha256, builtAt, gitSha
- `tools/` — snapshot of soak judge scripts (`Regress-Soak.py` and neighbors)
- `latest-good.txt` — folder name of the last human PASS `reason=regress`

## Archive after Release

```powershell
powershell -File script/Archive-Dll.ps1
```

After a Regress-Soak PASS:

```powershell
powershell -File script/Archive-Dll.ps1 -MarkLatestGood
```

## Reinstall without rebuilding

```powershell
powershell -File script/Install-ArchivedDll.ps1 -Version 1.24.3.19
python .dll-archive/tools/Regress-Soak.py --expect-version 1.24.3.19 --watch
```

Or restore the last known-good:

```powershell
powershell -File script/Install-ArchivedDll.ps1 -LatestGood
```
