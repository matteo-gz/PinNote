# Windows code signing & SmartScreen

PinNote ships a tiny native `PinNote.exe` (C# / WPF via `csc.exe`). Releases historically uploaded an **unsigned** PE directly from GitHub Actions. That is the primary reason browsers, SmartScreen, and some AV engines show **malware / “toxic” / Unknown publisher** warnings — not because the binary is an NSIS/Inno/Electron installer.

## Root cause (current / unsigned builds)

| Factor | Effect |
| :--- | :--- |
| No Authenticode signature | SmartScreen “Windows protected your PC”; browser download warnings; “Unknown publisher” |
| Primary CTA was a raw `.exe` URL | Chrome/Edge/Defender mark direct EXE downloads more aggressively than ZIP |
| New CI hash each release | Zero download reputation until users mark it as safe / Microsoft sees volume |
| Tiny PE (~70 KB) + HKCU Run + global hotkeys | Heuristic noise for some AV engines (false positives) |

Confirmed on `v1.2.2`: PE certificate directory size = **0** (unsigned).

## What actually fixes SmartScreen

1. **Sign with a real Authenticode certificate** (OV or EV code signing, or [Azure Trusted Signing](https://learn.microsoft.com/windows/security/application-security/security-features-for-windows-10/trusted-signing)).
2. **EV / Trusted Signing** → reputation is typically immediate. **OV** → reputation builds with downloads over time.
3. Submit false positives after signing:
   - [Microsoft Security Intelligence submission](https://www.microsoft.com/wdsi/filesubmission)
   - [VirusTotal](https://www.virustotal.com/) after each release hash changes

Self-signed certificates do **not** help SmartScreen.

## Repo support (already wired)

### Local build + sign

```powershell
$env:PINNOTE_SIGN_PFX = "C:\path\to\codesign.pfx"
$env:PINNOTE_SIGN_PASSWORD = "<pfx-password>"   # omit if PFX has no password
# optional: $env:PINNOTE_SIGN_TIMESTAMP_URL = "http://timestamp.digicert.com"
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

`build.ps1` skips signing when `PINNOTE_SIGN_PFX` is unset.

### GitHub Actions secrets

Configure repository secrets (Settings → Secrets and variables → Actions):

| Secret | Purpose |
| :--- | :--- |
| `WINDOWS_CERT_PFX_BASE64` | Base64 of the `.pfx` (e.g. `[Convert]::ToBase64String([IO.File]::ReadAllBytes('codesign.pfx'))`) |
| `WINDOWS_CERT_PASSWORD` | PFX password (use an empty secret only if the PFX truly has none) |

When `WINDOWS_CERT_PFX_BASE64` is present, `.github/workflows/release.yml` decodes it, sets `PINNOTE_SIGN_*`, and `build.ps1` signs before packaging. Releases without the secret still build (unsigned) so tags keep working until a cert is purchased.

### Distribution preferences

- Prefer the **ZIP** asset (`PinNote-v*-win.zip`) as the public download link (fewer browser EXE intercepts).
- Keep publishing `PinNote.exe` + `SHA256SUMS.txt` for power users and hash verification.
- After signing is enabled, cut a **new tag** so users get a signed binary (old unsigned hashes keep their bad reputation).

## Buying a certificate (maintainer checklist)

1. Purchase **OV Code Signing** or **EV Code Signing**, or enroll in **Azure Trusted Signing**.
2. Export / obtain a `.pfx` (or adapt the workflow for Trusted Signing’s `TrustedSigning` action — see Microsoft docs).
3. Add the two GitHub secrets above.
4. Push a new `v*` tag (or run **Build and Release PinNote** via `workflow_dispatch`).
5. Verify locally: `signtool verify /pa PinNote.exe` should succeed; Properties → Digital Signatures should list your publisher.
6. Submit the new SHA256 to Microsoft WDSI if Defender still warns during the reputation warm-up.

## User-facing workaround (unsigned builds)

Until a signed release exists: download the ZIP, verify `SHA256SUMS.txt`, then if SmartScreen appears use **More info → Run anyway**. That is a reputation/signing issue, not a PinNote compromise.
