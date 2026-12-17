# Privacy policy — Pool Tournament Manager

Last updated: 17 December 2026. This policy covers version 0.97 and later.

Pool Tournament Manager runs on your own computer. It has no account and no
server. Your tournament data stays on your computer. The app sends one short
request to GitHub at startup, and that request carries no personal data.

## Who is responsible

The project is free software under GPL-3.0, written and maintained by James
Milne ([atomictikijim](https://github.com/atomictikijim)) on
[GitHub](https://github.com/atomictikijim/pool-tournament-tracker). The person
who installs and runs the app is the tournament director, and that person
decides what data goes into it.

## What the app stores on your computer

The app stores what you type in, so that the next tournament can reuse it:

- **Players:** first name, last name, and, if you fill them in, email address,
  phone number, and the player's Fargo, TAP, APA 8-ball and APA 9-ball ratings.
- **Teams:** team name, division and the pool hall the team plays from.
- **Tournaments:** the format, the date, the entrants, the matches, the scores,
  the tables, the round times, entry fees, who has paid, and the prize payouts.
- **Appearance:** the colour scheme you picked.
- **App version:** a small text file that records which version last opened your data, so
  the first start after an upgrade can keep a protected backup.
- **Error log:** if the app hits an unexpected error, it writes the error text
  to a log file on your computer.
- **Backups:** timestamped copies of the database.

The app holds no other personal data. It does not read your contacts, your
files, your location or your clipboard.

## Where the data is kept

Everything sits in your own Windows user profile, under:

```
%LOCALAPPDATA%\PoolTournamentManager
```

- `pooltournament.db` is the SQLite database.
- `backups\` holds the automatic copies. The app keeps the newest twelve and
  deletes the rest.
- `logs\error.log` holds error text only.
- A small preferences file holds the colour scheme.
- A session marker file tells the app that the last run ended early.

The app never writes tournament data next to the program files. A standard
Windows user cannot write there, and an upgrade or a reinstall must not touch
your data.

## What the app sends over the internet

The app sends one request at startup. It asks the public GitHub releases API for
the latest release of this project:

```
https://api.github.com/repos/atomictikijim/pool-tournament-tracker/releases/latest
```

The request carries the app name as a user agent. It carries no name, no email
address, no tournament data and no identifier for your computer or your
installation. The app reads the answer and compares the version number with its
own. If a newer version exists, the app shows an **Update** button in the header.
You can ignore that button.

GitHub receives the request, as it receives any web request. GitHub's own
privacy statement applies to what GitHub records:
https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement

The request runs in the background. If there is no internet, or GitHub does not
answer within six seconds, the app starts as usual and says nothing. The app
never downloads or installs an update by itself.

That is the only network traffic the app makes. It has:

- no telemetry, analytics or crash reporting;
- no advertising or tracking code;
- no user account, sign-in or cloud sync;
- no upload of tournament data, screenshots or logs.

Links in the About window and in the in-app help open in your browser only when
you click them. From that moment, the website you opened has its own privacy
rules. The app adds nothing to the link.

## Files you export

The app can export a tournament as a CSV file or a web page. It asks where to
save the file and starts in your Documents folder. The exported page holds no
scripts, no tracking and no links to other sites, so it opens without any
network traffic. You decide who receives the file. Once you send it, the
recipient's copy is outside the app's control.

## Third-party components

The app is built with .NET, WPF, Entity Framework Core and SQLite. These
components run on your computer and send no data anywhere. The setup file is
made with Inno Setup. The app contains no third-party analytics or advertising
library.

## Keeping and deleting your data

- Records stay until you delete them in the app. Deleting a player or a team
  removes that row. A player who is still entered in a tournament is protected
  from deletion.
- Backups hold older copies of the same data. The app keeps twelve and deletes
  older ones. You can delete any backup from the **Backups** window.
- To erase everything, close the app and delete the folder
  `%LOCALAPPDATA%\PoolTournamentManager`. Nobody else has a copy.
- To uninstall, use **Apps** in Windows Settings, or **Uninstall** in the Start
  menu. The uninstaller removes the program. It leaves your data folder alone,
  so a later reinstall finds your tournaments again. Delete the folder yourself
  if you want the data gone.

The project keeps no copy of your data. There is nothing to request from the
author, because the author never receives it.

## Security

The database and the backups are ordinary files in your Windows profile. Windows
file permissions protect them: another Windows user on the same computer cannot
read them without an administrator account. The database is not encrypted with a
separate password. If you need that, keep the Windows account locked and use
full-disk encryption (BitLocker).

## Data about other people

The app stores names, and sometimes email addresses and phone numbers, of
players and team members. You enter that data, and you are responsible for it.
Tell the people you enter what you keep and why, and remove it when they ask.
The app never sends their details anywhere.

## Children

The app is a tool for tournament directors. It is not aimed at children, and the
author does not collect data from anyone.

## Changes to this policy

If a change to the app changes what it stores or sends, this file changes in the
same release and the date at the top changes. The full history is in the
repository, so you can see every version of this policy.

## Contact

Questions or a request about this policy: open an issue at
https://github.com/atomictikijim/pool-tournament-tracker/issues

The software comes with no warranty, as the GPL-3.0 licence states.
