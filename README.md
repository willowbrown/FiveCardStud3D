# Five Card Stud 3D

A 3D five card stud game made with Unity 6000.6.12f1. **[Download it from wilbrown.net](https://wilbrown.net/fivecardstud/).**

Open the folder in Unity once to create `FiveCardStud3D.sln`, open that in Visual Studio 2026
to edit the C# code, and use Unity Hub to run or build the game. The Windows installer script is `installer/FiveCardStud3D.iss`.

## Playing

In the lobby, type your name, pick one of the six avatars, then choose:

- **Single player**: you against five computer players.
- **Host an online table**: your screen shows an address. Others take over computer seats, up to six people.
- **Join table**: type the host's address.

Each hand: a 5 chip ante, one card face down and one face up. The lowest card showing brings in for 10.
Three more face up cards follow, with a betting round after each. Bets are 20 early and 40 late,
with at most three raises a round. A player who runs short is topped back up to 1000.

Keys on a computer: F fold, C check or call, R bet or raise, Space deal.

## Online play

- On the same Wi-Fi or network, use the address the host sees. Allow the game through the Windows firewall
  if asked.
- Over the internet, the host must forward TCP port 27515 on their router to their computer, and others
  type the host's public IP address.
- The connection is not encrypted and a table has no password, so anyone who can reach the port can sit down.
- The host's device runs the deck. Joined players are never sent another player's hidden card.

## Building

In Unity, use the **Five Card Stud** menu. Run **Set Up Project** first after changing avatars or settings.

| Platform | Output | Notes |
|---|---|---|
| Windows | `Builds/Windows/FiveCardStud3D.exe` | Keep the whole folder together |
| Android | `Builds/Android/FiveCardStud3D.apk` | Signed with a debug key; a Play Store release needs your own key |
| macOS | `Builds/macOS/FiveCardStud3D.app` | Not signed; on the Mac, right-click and choose Open |
| iOS | `Builds/iOS` (Xcode project) | Needs a Mac with Xcode and an Apple developer account to install |

## Code

- `Assets/Scripts/Core`: rules, computer players, table and networking (no Unity code).
- `Assets/Scripts/Game`: 3D room, avatars, cards, lobby and controls.
- `Assets/Editor`: asset import, icon, setup and builds.
- `Tools/CoreTests`: run `dotnet run --project Tools/CoreTests` to test the rules and networking.

## Credits

People and animations from the Microsoft Rocketbox library (MIT license, see `Assets/Rocketbox/LICENSE.md`).
Keep that license file with any copy you share.
