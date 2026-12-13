# Security

TanaHub is pre-release software. Security fixes target the current development branch; there are no published stable versions to maintain yet.

## Reporting a vulnerability

Use [GitHub private vulnerability reporting](https://github.com/Komortes/TanaHub/security/advisories/new) when available. If it is unavailable, contact the maintainer through [their GitHub profile](https://github.com/Komortes) to arrange a private report before sharing exploit details publicly.

Include the affected commit/version, OS, reproduction steps and expected impact. Do not include tokens, client secrets, API keys, `.settings.key`, `reader.key`, `reader.db`, private server addresses, personal images or a copy of your app-data folder.

## Local data and integrations

The SQLite library, settings and caches live in the user's app-data directory. Sensitive settings are encrypted with a key stored in that same directory. Encryption does not protect against an attacker who can read both the settings and the key under your OS account.

Online catalogs contact their providers. Recognition uploads the selected image when the user confirms a search. AniList import requires an explicitly connected account. Use an isolated profile for tests and revoke provider credentials if they may have leaked.

[Reading connections](docs/reading.md) send searches and chapter requests to
the chosen server and potentially its upstream source. Choose trusted servers.
Use HTTPS, especially with credentials. Unencrypted private LAN HTTP requires
explicit confirmation. Provider secrets are encrypted in `reader.db` with
`reader.key` in the same profile. Disconnect removes the local connection.
Revoke any compromised key on the server as well.

**Open CBZ** gives the desktop core read-only access to the selected comic.
The web interface cannot supply a path. Page data stays in memory and the
core releases the file when the session ends. The profile retains the last
100 file fingerprints and reading positions. A person with a copy of a
comic could match its fingerprint. Keep `reader.db` private.

Preview binaries are not a signed, notarized distribution channel. SHA-256 checksums verify file integrity; they do not establish publisher identity.
