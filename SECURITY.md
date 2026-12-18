# Reporting security issues

Please use [GitHub private vulnerability reporting](https://github.com/smafnan/codex-usage-widget/security/advisories/new) for potential vulnerabilities in the latest release.

Include the affected version, operating system, impact and minimal reproduction steps using invented data. Avoid uploading session logs, prompts, credentials, local paths, or screenshots of real usage. If the private form is unavailable, open a public issue requesting a private channel without disclosing the vulnerability.

Pulse only needs read access to the local Codex session directory and ordinary user preferences. It should never request API keys or ask you to disable system protections. Report unexpected requests or unexplained network activity privately.

Release files are built on GitHub Actions. Compare their SHA-256 hashes with the matching release manifest. The Windows installer has no publisher signature and the Mac application uses ad-hoc signing without Apple notarization.
