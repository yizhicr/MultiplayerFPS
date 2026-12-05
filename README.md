# MultiplayerFPS

A multiplayer first-person shooter built with Unity 6 and Photon PUN 2, for ECE3200 Assignment 3.

## Play it

Download `MultiplayerFPS-Windows.zip` from [Releases](../../releases), extract it and run `MultiplayerFPS.exe`.

Enter a nickname, then either create a room or click one in the rooms list. `QUICK MATCH` joins any open room, `OFFLINE TEST` starts a single-player session.

To run two clients on one machine, start the executable twice:

```
MultiplayerFPS.exe -host
MultiplayerFPS.exe -join
```

Both land in the room `AutoRoom`. Add `-room <name>` to use a different room name.

## Controls

| Input | Action |
| --- | --- |
| WASD / arrows | move |
| Space | jump |
| Shift | sprint |
| Ctrl / C | crouch |
| Left mouse / F | fire |
| Right mouse | aim down sights |
| R | reload |
| 1 / 2 / 3 / mouse wheel | switch weapon |
| Tab | scoreboard |
| T | chat (Enter to send, Esc to cancel) |
| M | next map (host only) |
| Esc | release the mouse cursor |

## Build from source

The project was made with Unity `6000.5.1f1`. Open this folder in that Unity version, then build a Windows 64-bit player. `Menu`, `Map1` and `Map2` are all in the build settings.

The Photon App ID lives in `Assets/Photon/PhotonUnityNetworking/Resources/PhotonServerSettings` — replace it with your own if you use a different PUN application.

## What is implemented

Assignment requirements:

1. Photon PUN 2 callbacks and multiplayer rooms — connect to the master server, join the lobby, create and join named rooms, live room list, scene load for everyone in the room (`RoomManager.cs`, `MenuUI.cs`).
2. Player movement — walking, sprinting, crouching, jumping and mouse look on a `CharacterController`, with gravity, coyote time, head bob and footstep audio (`PlayerController.cs`).
3. Gunplay and a Photon health system — raycast shooting with spread and pellets, damage sent to the target owner through a targeted RPC, the owner applies it and broadcasts death and respawn, health travels over Photon serialization so every client sees the same bar (`PlayerWeapon.cs`, `PlayerHealth.cs`, `PlayerNetwork.cs`).
4. Recoil — procedural view kick, weapon model kick, spread bloom and recovery per weapon (`PlayerWeapon.cs`, `PlayerController.AddRecoil`).
5. Weapon synchronisation over RPC — `RpcSetWeapon` broadcasts the selected weapon, and the weapon index is part of the serialized player state so late joiners see it.
6. Weapon switching — AK, pistol and shotgun with their own damage, fire rate, spread, magazine size and reload time, stored as `WeaponData` ScriptableObjects.

Bonus features:

- Two maps with real scene switching. The host presses M, the room property `m` keeps every client in sync, and the map rotates every 4 minutes (`MatchManager.cs`, `RoomManager.OnRoomPropertiesUpdate`).
- Room browser with custom names, live player counts and map names, plus quick match (`MenuUI.cs`).
- K/D statistics synced through Photon custom properties, Tab scoreboard, kill feed, hit markers and damage vignette (`MatchManager.cs`, `HUD.cs`).
- Text chat (`PlayerChat.cs`), nickname tags and health bars above other players.
- Aim down sights, muzzle flash, tracers, impact effects, and gunshot / reload / footstep audio.
- 1.5 s spawn protection, ammo refill on respawn, and respawning at the spawn point farthest from living enemies.

## Layout

```
Assets/           scenes, scripts, materials, Photon PUN 2 and the FPS game art pack
Packages/         package manifest and lock file
ProjectSettings/  Unity project settings, build settings, input and tag configuration
readme.txt        the assignment write-up
```
