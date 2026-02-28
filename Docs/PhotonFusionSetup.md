# Photon Fusion 2 Setup Guide
# Kurukshetra: Dharma Yuddha
# ─────────────────────────────────────────────

## Step 1: Create Photon Account & App
1. Go to https://www.photonengine.com/
2. Create account → Dashboard → Create App
3. Select: "Fusion" as app type
4. Note your App ID

## Step 2: Install Photon Fusion in Unity
1. Download Fusion 2 SDK from Photon website
2. Import the .unitypackage into your project
3. Window → Fusion → Setup → Enter your App ID

## Step 3: Network Project Config
Create a NetworkProjectConfig asset:
- Right-click in Project → Create → Fusion → Network Project Config
- Settings:
  - Tick Rate: 60 (60 Hz = 60 ticks per second)
  - Simulation: Server
  - Lag Compensation: Enabled
  - Physics: UnityPhysics
  - Scene Manager: Default

## Step 4: Register Network Prefabs
All prefabs with NetworkObject component MUST be registered:
1. Open NetworkProjectConfig
2. Drag all player prefabs, arrows, astras into "NetworkPrefabs" list
OR use the auto-register option:
- Window → Fusion → Prefab → Rebuild Prefab Table

## Step 5: Scene Setup
In Kurukshetra.unity:
1. Create empty GameObject → Add NetworkRunner component
2. Add our NetworkManager.cs script
3. Connect spawn point references
4. Add NetworkProjectConfig to runner

## Step 6: Player Prefab Setup
Each player prefab needs:
- NetworkObject (auto-generates NetworkId)
- NetworkTransform (syncs position/rotation)
- NetworkRigidbody or NetworkCharacterController
- NetworkMecanimAnimator (for animation sync)
- PlayerController.cs
- PlayerInputHandler.cs
- CombatSystem.cs
- CharacterClass (Archer/Gada/Spear/Support/Commander)
- DharmaSystem.cs
- Capsule Collider (or CharacterController)
- Layer: "Player"

## Step 7: Arrow Prefab Setup
Arrow prefab needs:
- NetworkObject
- NetworkTransform
- ArrowProjectile.cs
- Trail Renderer (for visual trail)
- Particle System (hit effect, pre-disabled)
- Rigidbody (is kinematic = true, we control physics manually)
- Layer: "Projectile"

## Step 8: Mobile Network Optimization
In NetworkProjectConfig:
- Enable: Delta compression on transforms
- Enable: Client prediction for movement
- Compression: ZLIB on payload

Build Settings → Player Settings:
- Strip Engine Code: Enabled
- Managed Stripping Level: Medium

## Step 9: Testing
1. File → Build Settings → Build for Android (or use Unity Play Mode)
2. Run 2 Unity instances: File → Open → New Window
3. One instance clicks "Host", other clicks "Join"
4. Test with 5+ players using Photon's built-in Region tools

## Photon Dashboard Configuration
In dashboard.photonengine.com:
- Regions: Enable Asia (ap), US East (us), Europe (eu)
- Max CCU per plan:
  - Free: 20 CCU
  - Indie: 100 CCU ($95/mo)
  - Start: 500 CCU ($195/mo)
  - Business: 1000+ CCU (enterprise)
- For 50-player matches: You need enough CCU for concurrent players
  - 10 simultaneous matches × 50 players = 500 CCU minimum

## Recommended Fusion Settings for 50-Player Mobile
```
NetworkProjectConfig:
  TickRate: 60
  MaxPeers: 52         (50 players + 2 overhead)
  InputBufferSize: 4
  LagCompensation:
    MaxPlayers: 50
    History: 60 ticks  (1 second history for lag comp)
  Compression: Enabled
  DeltaCompression: Enabled
```

## Anti-Cheat Notes (Server-Authoritative)
- NEVER trust client-sent damage values
- All hit detection runs on server (HasStateAuthority)
- Player position validated server-side every tick
- LagCompensation.Raycast() used for all hit detection
  (accounts for network latency in hit registration)
