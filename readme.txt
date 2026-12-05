MultiplayerFPS — ECE3200 Assignment 3
=====================================

Build
-----
Windows 64-bit player, built with Unity 6000.5.1f1 + Photon PUN 2 (free tier).
The executable is this folder: MultiplayerFPS.exe
The Unity project (Assets / Packages / ProjectSettings) sits one level above.

How to play
-----------
1. Run MultiplayerFPS.exe
2. Type a nickname, then click CREATE ROOM, or click a room in the ROOMS list to join it.
   (QUICK MATCH joins any open room, OFFLINE TEST starts a single-player session.)
3. For a two-client check on one machine, start the exe twice:
      MultiplayerFPS.exe -host            (creates "AutoRoom")
      MultiplayerFPS.exe -join            (joins "AutoRoom")
   optional: -room <name> to use a specific room name.

Controls
--------
WASD / arrows   move                Space     jump
Shift           sprint              Ctrl / C  crouch
Left mouse / F  fire                Right mouse  aim down sights
R               reload              1 / 2 / 3 / mouse wheel  switch weapon
Tab             scoreboard          T         chat (Enter to send, Esc to cancel)
M               next map (host)     Esc       release the mouse cursor

Implemented — assignment basics
-------------------------------
1. Photon PUN 2 callbacks and multiplayer rooms
   - Connect to the Photon master server, join the lobby, create / join named rooms,
     live room list, automatic scene load for everyone in the room (RoomManager.cs, MenuUI.cs).
2. Player movement: walking, sprinting, crouching, jumping, mouse look
   - CharacterController based, gravity, coyote time, head bob, footstep audio (PlayerController.cs).
3. Gunplay + Photon health system
   - Raycast shooting with spread and pellets; damage is sent to the target owner through a
     targeted RPC; the owner applies it, broadcasts death and respawns; health values travel
     over Photon serialization so every client sees the same health bar (PlayerWeapon.cs,
     PlayerHealth.cs, PlayerNetwork.cs).
4. Recoil
   - Procedural view kick (pitch + random yaw), weapon model kick, spread bloom and recovery
     per weapon (PlayerWeapon.cs, PlayerController.AddRecoil).
5. Weapon synchronisation over RPC
   - The selected weapon is broadcast with RpcSetWeapon to every other client, and the current
     weapon index is also part of the serialized player state for late joiners (PlayerWeapon.cs).
6. Weapon switching
   - Three weapons (AK rifle / pistol / shotgun) with individual damage, fire rate, spread,
     magazine size and reload time; switch with 1-3 or the mouse wheel, with reload and ammo
     handling (WeaponData ScriptableObjects + PlayerWeapon.cs).

Bonus features (also listed here for grading)
---------------------------------------------
* Multiple maps with real scene switching: Map1 (snow arena) and Map2 (urban block).
  The host presses M to switch, the room property "m" keeps every client in sync, and the
  map rotates automatically every 4 minutes (MatchManager.cs, RoomManager.OnRoomPropertiesUpdate).
* Room browser: create rooms with custom names, live room list with player count and map,
  click to join, quick match (MenuUI.cs).
* Synchronised K/D statistics through Photon custom properties, scoreboard on Tab,
  kill feed, hit markers and damage vignette (MatchManager.cs, HUD.cs).
* Text chat between players (PlayerChat.cs), nickname tags and health bars above other players.
* Aim down sights (right mouse), muzzle flash, tracers, impact effects, gunshot / reload /
  footstep audio.
* Spawn protection for 1.5 s after respawning, ammo refill on respawn, respawn at the spawn
  point farthest from living enemies.

Notes
-----
* App ID is configured in Assets/Photon/PhotonUnityNetworking/Resources/PhotonServerSettings.
* Two maps are included in the build settings: Menu, Map1, Map2.
