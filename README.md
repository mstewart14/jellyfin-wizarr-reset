<p align="center"><img src="images/logo.svg" width="160" alt=""></p>

<p align="center">
  <a href="https://raw.githubusercontent.com/mstewart14/jellyfin-wizarr-reset/main/manifest.json"><img alt="Add to Jellyfin: Plugin Repository" src="https://img.shields.io/badge/Add%20to%20Jellyfin-Plugin%20Repository-blue?logo=jellyfin&amp;style=for-the-badge"></a>
  <a href="https://github.com/mstewart14/jellyfin-wizarr-reset/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/mstewart14/jellyfin-wizarr-reset?style=for-the-badge"></a>
</p>

# Wizarr Password Reset for Jellyfin

When someone presses **Forgot password** in Jellyfin, this plugin e-mails them a one-time
[Wizarr](https://github.com/wizarrrr/wizarr) reset link. They pick a new password on Wizarr's reset page, and
Wizarr sets it in Jellyfin.

Jellyfin's built-in reset writes a PIN to a file on the server, which only helps if the user can ask the admin
for it, and it refuses requests from outside the local network. This plugin replaces that for the users you
choose. It uses Jellyfin's own reset hook (`IPasswordResetProvider`), so it appears as a choice in each user's
**Password reset provider** setting. It doesn't watch files, patch the web client or replace Jellyfin pages.

- Works from outside the home network.
- Shows its own message in every Jellyfin app after **Forgot password**.
- Matches only Wizarr accounts on a Jellyfin server, so a Navidrome or Plex user with the same name gets nothing.
- One small DLL, no extra libraries.

## Requirements

| | |
|---|---|
| Jellyfin | **10.11.2 or later**. 10.11.2 changed the reset hook, so earlier versions can't load the plugin. Tested on 10.11.11. |
| Wizarr | **v2025.12.0 or later**, which added the password-reset API and the `/reset/` page. Wizarr must already manage this Jellyfin server. |
| E-mail | An SMTP account that accepts STARTTLS, usually on port 587. Port 465 (implicit TLS) isn't supported by .NET's mail client. |
| Network | Jellyfin must reach Wizarr's API, and users' browsers must reach Wizarr's `/reset/` page. |

## Install

**From the plugin catalog (recommended).** In Jellyfin open **Dashboard → Plugins**, go to the repository
settings and add

```
https://raw.githubusercontent.com/mstewart14/jellyfin-wizarr-reset/main/manifest.json
```

then install **Wizarr Password Reset** from the catalog and restart Jellyfin. Updates then show up in
Jellyfin's plugin list.

**By hand.** Download `jellyfin-wizarr-reset_<version>.zip` from
[Releases](https://github.com/mstewart14/jellyfin-wizarr-reset/releases), unzip its folder into Jellyfin's
`plugins` directory (`/config/plugins/` in the official container), give it the same owner as the other
plugin folders, and restart Jellyfin.

If you use the older *Wizarr Password Recovery* plugin, uninstall it first: both would react to a reset request.

## Set up

Open **Dashboard → Plugins → Wizarr Password Reset** and work through the steps in order. The check buttons
save the form first, then test what was saved.

### 1. Connect to Wizarr

- **Wizarr URL** is how *Jellyfin* reaches Wizarr. With both in Docker, put them on a shared network and use
  the container name, for example `http://wizarr:5690`.
- **Wizarr API key**: create one in Wizarr under **Settings → API Keys**.
- **Public Wizarr URL** is the address *users* open from the e-mail, for example `https://wizarr.example.com`.
  Sub-paths work. Leave it empty only if the Wizarr URL is already public.

The `/reset/` page must open from the internet with no login in front of it. If a reverse proxy puts an auth
middleware or a bot challenge on Wizarr, exclude `/reset/` from it.

### 2. Make the names match

The plugin finds a person by asking Wizarr for an account that matches **all** of the following. Most failed
resets come from one of them.

| What must match | Jellyfin side | Wizarr side | Rule |
|---|---|---|---|
| **Username** | Dashboard → Users | Wizarr → Users | Exactly the same, **case-sensitive**: `Alice` is not `alice`. Wizarr copies usernames when it syncs users; after renaming someone in Jellyfin, sync again in Wizarr. |
| **Server type** | | The server the account belongs to | Must be a Jellyfin server. Accounts on Plex, Navidrome and others are ignored. |
| **Server name** (only with two or more Jellyfin servers in Wizarr) | *not used* | Wizarr → Settings → Servers → **Name** | Put Wizarr's name for this server in the plugin's **Server name in Wizarr** field. Case doesn't matter. |
| **E-mail address** | *Jellyfin has no e-mail field* | On the user's account in Wizarr | Must be a valid address. Wizarr is the only place it's stored. |

**Server name in Wizarr** is the one people get wrong. It's the name the server has *in Wizarr's server list*,
not Jellyfin's own server name (Dashboard → General → Server name). The two are often different:

| Jellyfin's server name | Wizarr's name for it | Put in the plugin |
|---|---|---|
| `My Jellyfin` | `Media.example` | `Media.example`, or leave it empty if Wizarr has only this one Jellyfin server |

If Wizarr manages one Jellyfin server, leave the field empty. **Save and check Wizarr** shows the name Wizarr
uses, and when the field matches no server it lists the names that exist.

To check one person, type their Jellyfin username under **Jellyfin username to look up** and press **Save and
check Wizarr**. It says whether they'd get an e-mail and shows the address masked (`a***@example.com`).

### 3. E-mail

Fill in the SMTP host, port 587 with STARTTLS, the username and password (hosted mail usually wants the full
address as the username) and the sender address, then press **Save and send test e-mail**.

The subject and body are templates with `{username}`, `{server}`, `{link}` and `{expires}`; `{link}` is
required. The e-mail is sent as plain text and as HTML.

### 4. Choose who uses it

Under **Users**, press **Give all users the Wizarr reset**, and turn on **Give new users the Wizarr reset** so
accounts Wizarr creates later get it too. Administrators stay on Jellyfin's PIN reset while **Keep
administrators on Jellyfin's PIN reset** is on (the default), so e-mail is never a way into an admin account.

### 5. Test it

From a phone on mobile data, press **Forgot password** for a non-admin user, open the e-mailed link, set a new
password and log in with it. That covers every step, including outside access to `/reset/`.

Optional: add a line to the login disclaimer (**Dashboard → General → Branding**), such as
*"Forgot your password? Press Forgot password and we'll e-mail you a link."*

## Troubleshooting

Every request writes one line to Jellyfin's log that starts with `Wizarr reset` and names the user:

```sh
docker logs --since 30m jellyfin 2>&1 | grep -i "wizarr reset"
```

| The log line says | Fix |
|---|---|
| `link … sent to a***@…` | The plugin's part worked. Check spam and your mail provider's sending log. |
| `no Jellyfin account with exactly this name` | The username differs in Wizarr (check the case), or Wizarr hasn't synced the user yet. |
| `has this user, but on no server named "…"` | **Server name in Wizarr** is wrong. **Save and check Wizarr** lists the right names. |
| `on more than one Jellyfin server` | Set **Server name in Wizarr**. |
| `no valid e-mail address` | Add the address to the user's account in Wizarr. |
| `per-user cooldown … Next one allowed in N min` | One request per user per cooldown, failed attempts included. Lower the cooldown while testing; it applies at once. |
| `hourly cap … reached` | Too many requests across all users. Raise **Most reset e-mails per hour** if that's normal for you. |
| `refused: administrators are excluded` | Admins use Jellyfin's PIN reset. Test with a normal user. |
| `refused: … outside the local network` | Turn on **Answer requests from outside the local network**. |
| `failed: … SMTP AUTH is required` | Fill in the SMTP username and password. |
| *no line at all* | The user isn't on this reset provider (Dashboard → Users → the user → Password reset provider), or the username doesn't exist in Jellyfin. |

**"Forgot password" still shows Jellyfin's PIN message.** Either the username doesn't exist in Jellyfin, or the
account still uses Jellyfin's PIN reset. Jellyfin always hands unknown usernames to its own PIN reset; no
plugin can change that.

**After the message, Jellyfin shows a PIN form.** The web client always opens it. These users don't need it:
the default message tells them they can close the window.

## Security

- **The answer never depends on the outcome.** For users on this provider, "Forgot password" shows the same
  text whether or not an e-mail goes out, whether the account has an address, and whether Wizarr is up. The
  work happens in the background after the answer.
- **Limits:** one request per user per cooldown (15 min by default) and a cap per rolling hour across all users
  (20 by default). A request counts even when no e-mail follows, so the button can't be used to probe Wizarr
  quickly. At most 32 requests wait in the queue; more are dropped and logged.
- **Administrators** stay on Jellyfin's PIN reset by default.
- **The API key** is sent only to the configured Wizarr URL. Redirects are not followed, because .NET would
  carry the key's header on to the redirect target. Replies over 1 MB, non-JSON replies and reset codes that
  aren't plain letters and digits are refused.
- **E-mail:** values are HTML-encoded in the HTML part and line breaks are removed from the subject (no header
  injection). Port 465 is refused, and so is a login without STARTTLS, so the SMTP password never travels in
  clear text.
- **Logs** show the username and a masked address, never the code or the link.
- **The settings page** never sends saved secrets back to the browser; an empty secret field keeps the saved
  value. The check endpoints need an administrator and never return a code, a key or a full address.
- **Known limit:** unknown usernames get Jellyfin's PIN message and known ones get this plugin's, so someone
  comparing the two can tell that an account exists. Jellyfin decides that before any plugin is asked.

Wizarr's reset links are single-use and expire after 24 hours, and a new request cancels older unused links.

## How it works

```
Forgot password ─▶ WizarrPasswordResetProvider ─▶ bounded queue (32) ─▶ ResetWorker, one at a time
                   answers at once, same text                            │
                                                                         ▼
               ResetProcessor: throttle ─▶ Wizarr GET /api/users?username= ─▶ POST /api/users/{id}/reset-password
                                       ─▶ e-mail <public Wizarr URL>/reset/<code> via SMTP (STARTTLS)
```

| Folder | What it holds |
|---|---|
| `Reset/` | The provider, the queue, the worker, the throttle, the processor |
| `Wizarr/` | The client for Wizarr's users, servers and reset endpoints |
| `Email/` | Templates (values are encoded, never trusted) and the SMTP sender |
| `Users/` | Gives new users this provider, if the admin turned that on |
| `Api/` | Admin-only checks for the settings page |
| `Configuration/` | The settings, their validation and the settings page |

The plugin never calls `IUserManager.Users` or `GetUsers()`: Jellyfin replaced one with the other within
10.11, so using either would break the plugin on one side of that change. Bulk changes on the settings page go
through Jellyfin's REST API instead.

## Uninstall

Press **Give all users Jellyfin's PIN reset back** first. If you forget, Jellyfin falls back to its PIN reset
by itself.

## Build

```sh
./scripts/build.sh     # tests and packages in a throwaway mcr.microsoft.com/dotnet/sdk:9.0 podman container
```

Output: `artifacts/jellyfin-wizarr-reset_<version>.zip`, holding one `Wizarr Password Reset_<version>/` folder.
Without podman, `dotnet test` and `dotnet publish src/Jellyfin.Plugin.WizarrReset -c Release` with the .NET 9
SDK do the same. `scripts/release.sh` builds, adds the version to `manifest.json`, tags it and publishes the
GitHub release.

## License

GPL-3.0-only, because Jellyfin plugins link against Jellyfin's GPL libraries. See [LICENSE](LICENSE).

Not affiliated with the Jellyfin or Wizarr projects.
