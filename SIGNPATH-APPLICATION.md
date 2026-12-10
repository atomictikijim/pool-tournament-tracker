# SignPath Foundation application — filled answers

Form: https://signpath.org/apply

Copy each block into the form field with the same name. The form text can change
between now and when you send it. If a field is not here, answer it from the
facts below.

## What is ready and what is not

| Field | Who fills it |
| --- | --- |
| Project Name | Ready |
| Repository URL | Ready |
| Homepage URL | Ready |
| Download URL | Ready |
| Privacy Policy URL | Ready |
| Wikipedia URL | Ready (leave blank) |
| Tagline | Ready |
| Category | Ready (pick the closest item in the list) |
| Description | Ready |
| Reputation | Ready, but see the warning below |
| Maintainer Type | Ready |
| Build System | Ready |
| First Name, Last Name | Ready, but check the spelling |
| Email | **You** — needs your address |
| Password | **You** — the form makes your account |
| Company Name | Ready (leave blank) |
| Primary Discovery Channel | **You** — only you know how you found SignPath |
| Exact source of the discovery | **You** — same reason |
| Terms and privacy consent boxes | **You** — only you can agree |

## The fields

### Project Name

```
Pool Tournament Manager
```

### Repository URL

```
https://github.com/atomictikijim/pool-tournament-tracker
```

### Homepage URL

```
https://github.com/atomictikijim/pool-tournament-tracker
```

The project has no separate website. The repository page is the home page, and
the form allows that.

### Download URL

```
https://github.com/atomictikijim/pool-tournament-tracker/releases/latest
```

The help text asks that this page names SignPath. The releases page shows the
release notes, and the release workflow puts this line at the top of them:

```
Free code signing provided by SignPath.io, certificate by SignPath Foundation.
```

No person has to type it. `.github/workflows/release.yml` adds the line when it
creates the release, after GitHub writes the generated notes. Release v0.96 was
published before that step existed, so its page does not have the line yet. Edit
that release's notes once if you want the page right before you send the form.

### Privacy Policy URL

```
https://github.com/atomictikijim/pool-tournament-tracker/blob/master/PRIVACY.md
```

### Wikipedia URL

Leave blank. The project has no Wikipedia page.

### Tagline

```
A Windows desktop app that runs a pool tournament from roster to prize payout, with a live display screen for the room.
```

### Category

Choose `Utilities` if the list has it. Otherwise choose `Games`. The app is a
desktop tool for a bar, club or league night.

### Description

```
Pool Tournament Manager is a free, open-source Windows desktop application for running pool tournaments at a bar, club or league night. A tournament director keeps a roster of players (with Fargo, TAP and APA ratings) or teams, then runs one of six formats: single elimination, double elimination, modified single elimination (the APA qualifier format), round robin, ring game and chip tournament. The app builds the bracket, seeds the entrants, tracks scores and tables, takes entry fees, works out the host cut and the prize payouts, and shows live results on a second screen. It also handles APA team round times and sudden-death times.

All data stays on the user's computer, in a local SQLite database under %LOCALAPPDATA%\PoolTournamentManager. There is no account, no server and no telemetry. At startup the app sends one request to the public GitHub releases API to see whether a newer version exists; that request holds no personal data and no tournament data, and the check can be ignored.

The app is written in C# for .NET and WPF. It is built from this repository with dotnet publish on GitHub-hosted runners in GitHub Actions, and packed with Inno Setup into one setup file. Each release publishes two files: the application exe and the setup exe. Both are built from this repository only, and both need a signature. The project is licensed under GPL-3.0, with no dual licensing and no proprietary component. The source code, build scripts and workflow files are public.
```

### Reputation

```
Pool Tournament Manager is a public, actively maintained open-source project on GitHub, licensed GPL-3.0. It has 88 tagged releases from 6 July 2026 to 10 December 2026; the current one is v0.96, which ships a Windows setup file and has the same source in this repository. Every change is built and tested by GitHub Actions on GitHub-hosted runners, and a test in the repository checks how the build is signed. The repository holds the full source, the build scripts, the installer script, the release workflow, the code signing policy and the privacy policy.

The project is new and small: the GitHub page shows 0 stars, and the release files have had a few downloads so far. The author is the only committer.
```

Do not write a star or download number that is not on the page when you send
the form.

### Maintainer Type

```
Individual
```

### Build System

```
GitHub Actions
```

The build runs on GitHub-hosted `windows-latest` runners. The release workflow
is `.github/workflows/release.yml`.

### First Name and Last Name

```
James Milne
```

Check that the form has two boxes, and put the name in the way your SignPath
account will show it. The account holder is the "approver" role in the README.

### Email

Your own address. SignPath sends the account details and the decision there.
Use one you check often, and do not use a forwarding address that drops mail.

### Password

Choose one for the new SignPath account. Use a long password and store it in a
password manager.

### Company Name

Leave blank. This is an individual project.

### Primary Discovery Channel

Choose the true answer: how you first found out about SignPath. Only you know
this. A search engine, a link in another project, a blog post and a conference
talk all give a different answer.

### Please specify the exact source

If the form asks, write the page or the project that named SignPath. For
example, the URL of a project whose README linked to signpath.org. Do not write
a source that you cannot point to.

## Things the reviewer can check, and they will

- `README.md` has a `## Code signing policy` section with the exact line "Free
  code signing provided by SignPath.io, certificate by SignPath Foundation", the
  three roles, and the privacy statement.
- `PRIVACY.md` describes every file the app writes and the one network request.
- `LICENSE` is GPL-3.0. There is no second, commercial licence.
- The project is released: v0.96 has a setup file on the releases page.
- Every release is built on GitHub-hosted runners, and the signing script is the
  same one a local build uses.
- The product name in the file metadata must be `Pool Tournament Manager`, and
  the file version must be equal in both signed files. The SignPath artifact
  configuration enforces this after approval.

## The weak point

SignPath says that a downloadable program needs "a certain verifiable
reputation", because their name goes on the signature. This project has 0
stars and a few downloads. The reviewer can refuse for that reason alone, and
the answer to this form cannot change it.

If you want more weight before you send the form, these help and none of them
is a promise:

- Publish the setup in a package manager, for example a
  [winget](https://github.com/microsoft/winget-pkgs) manifest.
- Post the release where pool players and league directors read, and keep the
  links.
- Ask a few people to install v0.96 from the releases page, so the download
  count is not one.

You can send the form as it is. A refusal costs nothing but time, and the
project stays unsigned until then.

## What you must do yourself

1. **Make the SignPath account** on the application form: your name, your email,
   your password, and the consent boxes.
2. **Turn on multi-factor authentication** on GitHub, if it is not on. SignPath
   requires it for every person on the project.
3. **Send the form** with the answers above. Keep the confirmation mail.
4. **Answer their email.** SignPath replies with questions or a decision. Reply
   with facts from this file.
5. **Tell me the result.** If they approve, I write the two signing steps for
   `.github/workflows/release.yml`, add the notes and bump the version. If they
   refuse, we take the next route: a bought certificate, or Azure Artifact
   Signing.

After approval, these steps are also yours, because they happen inside your
SignPath account:

6. **Install the SignPath GitHub App** (https://github.com/apps/signpath) on the
   repository, so SignPath can check that each file comes from a build of this
   repository.
7. **Create one API token** in SignPath for the release workflow, and read the
   names of your organization, project and signing policy. Give me the values
   as repository secrets `SIGNPATH_API_TOKEN`, `SIGNPATH_ORGANIZATION_ID`,
   `SIGNPATH_PROJECT_SLUG` and `SIGNPATH_POLICY_SLUG`.
8. **Approve each signing request.** SignPath asks a person to approve every
   release before it signs. This is the "approver" role in the README.

Until a file is signed, the release stays unsigned and the log says so. Nothing
in the repository breaks while we wait.
