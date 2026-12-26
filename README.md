# Taco Browser

Personal build of the portable Windows browser shell (WebView2 / Chromium) with two isolated trust profiles,
built-in DoH/DoT resolution, proxy/PAC overrides and connection diagnostics. Runs from any
user-writable folder such as `%LOCALAPPDATA%\PBrowser`; no installer, no admin.

The executable is still `PBrowser.exe`, so existing folders and shortcuts keep working.

## Features

- **Taco Browser chrome** — custom tab strip, omnibox, navigation toolbar, one-click trust-mode
  chip, warm personal new-tab page and app icon.
- **Compatibility mode** — uses the Windows certificate store, so a network's TLS-inspecting
  proxy root that is installed by the machine is trusted and HTTPS sites load cleanly.
- **Detection mode** — validates the served certificate chain against a bundled Mozilla root
  store instead of the Windows store. A TLS-intercepting proxy is reported as a warning banner
  and in diagnostics rather than silently accepted.
- **Isolated profiles** — each mode has its own config, cookies, cache and storage under
  `profiles\compat\` and `profiles\detect\`; switching modes restarts the engine in the other
  profile so state never leaks.
- **DNS** — system resolver, or Cloudflare / Quad9 / NextDNS DoH (and DoT preference for the
  diagnostics probe), plus hosts overrides.
- **Path out** — HTTP or SOCKS5 proxy, PAC URL override or the system proxy/PAC, per-site
  direct rules.
- **Diagnostics** — host, active path, DNS answer, certificate chain/issuer, and UDP 443
  reachability (to warn that QUIC will fall back to TCP).
- **Clean session** — "Clear session" removes the active profile's cookies, cache and storage.

## Run

1. Unzip `PBrowser-win-x64-portable.zip` into a folder you can run programs from, e.g.
   `%LOCALAPPDATA%\PBrowser`. Keep all files from the zip in the same folder — `PBrowser.exe`
   uses the DLLs beside it.
2. Double-click `PBrowser.exe`. No admin prompt.
3. If WebView2 is not already on the machine, run `MicrosoftEdgeWebView2Setup.exe` first (it
   installs the Evergreen WebView2 Runtime per user; no admin required).

If PBrowser does not start, check `PBrowser-startup.log` in the same folder as `PBrowser.exe`
(or in `%LOCALAPPDATA%\PBrowserData` when the program folder is read-only). A fatal startup error
also opens a dialog with the details. If the program folder is read-only, profiles are stored in
`%LOCALAPPDATA%\PBrowserData` automatically.

The **≡** menu (top right) opens *Network & trust* settings, *Connection diagnostics*,
*Clear this profile's session* and *Exit*. The mode chip left of the menu toggles
Compatibility / Detection.

## Notes and limits

- WebView2 does not expose a public switch that forces its own resolver to use DoH/DoT for
  every browser lookup; the settings are applied as Chromium command-line switches and the
  diagnostics probe uses the built-in DoH/DoT resolver directly. The OS resolver remains
  reachable for anything Chromium cannot route through the DoH template.
- Certificate pinning hooks and arbitrary TLS-fingerprint shaping require patching Chromium
  or a local terminating proxy; this build reports interception rather than actively
  pinning or bypassing it.
- Unsigned builds may trigger SmartScreen. For managed machines, sign with an
  organization-trusted code-signing certificate.

## Build

GitHub Actions builds on every push to `main` and uploads `PBrowser-win-x64-portable.zip`.
Locally:

```
dotnet publish PBrowser.csproj -c Release -r win-x64 --self-contained true -o publish
```
