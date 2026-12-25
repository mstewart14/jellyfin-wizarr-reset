# Changelog

## 1.0.2

- The plugin now has a logo, shown on its card in Jellyfin's plugin list and catalog, also for manual installs.
- No change to how resets work.

## 1.0.1

First public release.

- "Forgot password" e-mails a one-time Wizarr reset link to the address Wizarr holds for the Jellyfin account.
- Works from outside the local network; administrators stay on Jellyfin's PIN reset by default.
- Settings page with checks: "Save and check Wizarr" (optionally for one username) and "Save and send test e-mail".
- "Server name in Wizarr" is checked against Wizarr's server list; a wrong name is reported with the names that exist.
- Per-user cooldown and hourly cap; the log says which limit applied and when the next request is allowed.
- Every lookup outcome has its own plain log message.
- Give all users, or new users, the Wizarr reset from the settings page, and give everyone the PIN reset back.
- Requires Jellyfin 10.11.2 or later and Wizarr v2025.12.0 or later.
