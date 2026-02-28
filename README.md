# ⚔️ Kurukshetra: Dharma Yuddha
### AAA-Quality 50-Player Multiplayer Mahabharata War Game

```
  ██╗  ██╗██╗   ██╗██████╗ ██╗   ██╗██╗  ██╗███████╗██╗  ██╗███████╗████████╗██████╗  █████╗
  ██║ ██╔╝██║   ██║██╔══██╗██║   ██║██║ ██╔╝██╔════╝██║  ██║██╔════╝╚══██╔══╝██╔══██╗██╔══██╗
  █████╔╝ ██║   ██║██████╔╝██║   ██║█████╔╝ ███████╗███████║█████╗     ██║   ██████╔╝███████║
  ██╔═██╗ ██║   ██║██╔══██╗██║   ██║██╔═██╗ ╚════██║██╔══██║██╔══╝     ██║   ██╔══██╗██╔══██║
  ██║  ██╗╚██████╔╝██║  ██║╚██████╔╝██║  ██╗███████║██║  ██║███████╗   ██║   ██║  ██║██║  ██║
```

---

## 🎮 Game Overview

**Kurukshetra: Dharma Yuddha** is a 50-player mobile multiplayer war game inspired by the 
Mahabharata Kurukshetra war. Two teams — Pandavas vs Kauravas — battle for dominance across 
an epic battlefield with mythological weapons, class abilities, and a unique Dharma system.

| Feature | Details |
|---------|---------|
| Players | 50 (25v25) |
| Match Duration | 20–30 minutes |
| Platform | iOS + Android (Unity) |
| Engine | Unity 2023 LTS (URP) |
| Multiplayer | Photon Fusion (Server Authoritative) |
| Backend | Node.js + Express + MongoDB |
| Auth | Firebase Authentication |
| Hosting | AWS (EC2 + MongoDB Atlas) |

---

## 🏗️ Project Structure

```
KurukshetraGame/
├── Unity/
│   └── Assets/
│       └── Scripts/
│           ├── Player/
│           │   ├── PlayerController.cs      ← Movement, sprint, dodge, jump
│           │   └── PlayerInputHandler.cs    ← Fusion input struct & collection
│           ├── Combat/
│           │   ├── CombatSystem.cs          ← Melee, ranged, health, armor, anti-cheat
│           │   └── ArrowProjectile.cs       ← Lag-compensated arrow with arc
│           ├── Characters/
│           │   └── CharacterClasses.cs      ← All 5 classes (Archer, Gada, Spear, Support, Commander)
│           ├── Abilities/
│           │   └── DivyaAstra.cs            ← AOE divine weapon with expansion
│           ├── Network/
│           │   ├── NetworkManager.cs        ← Photon Fusion session & matchmaking
│           │   └── BackendService.cs        ← REST API client (Firebase auth)
│           ├── Managers/
│           │   ├── GameManager.cs           ← Match state, kills, win conditions
│           │   └── SpawnAndPoolManager.cs   ← Team spawns + object pooling
│           ├── UI/
│           │   └── UIManager.cs             ← HUD, kill feed, scoreboard, match result
│           └── Systems/
│               └── HelperSystems.cs         ← Camera, VFX, Audio, CameraShake
│
└── Backend/
    ├── src/
    │   ├── server.js          ← Express entry point
    │   ├── models/index.js    ← MongoDB schemas (Player, Match, Leaderboard, Shop)
    │   ├── routes/api.js      ← All REST endpoints
    │   └── middleware/auth.js ← Firebase + server token auth
    ├── package.json
    └── .env.template          ← Environment variables template
```

---

## 🚀 Quick Start

### Prerequisites
- Unity 2023.2 LTS with URP
- Node.js 18+
- MongoDB Atlas account (free tier works for dev)
- Firebase project
- Photon Fusion account (free tier: 20 CCU)

---

### 1️⃣ Unity Setup

```bash
# 1. Open Unity Hub → Add project from disk → select Unity/ folder
# 2. Install packages via Package Manager:
#    - Photon Fusion 2 (from Photon website)
#    - Firebase SDK for Unity (Auth + Firestore)
#    - TextMeshPro
#    - Universal RP

# 3. In Photon Hub window, enter your App ID from photon.io dashboard
# 4. Configure Firebase: put google-services.json in Assets/StreamingAssets/
```

**Fusion Network Config** (in Unity Editor):
- Create a `NetworkProjectConfig` asset
- Set Game Mode: `Server` for dedicated, `AutoHostOrClient` for P2P fallback
- Tick count: `60` (60 Hz server)
- Enable: `Server Physics`, `Lag Compensation`

---

### 2️⃣ Backend Setup

```bash
cd Backend

# Install dependencies
npm install

# Copy environment template
cp .env.template .env
# Edit .env with your MongoDB URI, Firebase credentials, etc.

# Development
npm run dev

# Production
npm start
```

**Endpoints Overview:**

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| POST | /api/players/register | Firebase | Register new player |
| GET | /api/players/me | Firebase | Get own profile |
| GET | /api/players/:username | Public | Get player profile |
| PUT | /api/players/me | Firebase | Update profile |
| GET | /api/players/me/history | Firebase | Match history |
| POST | /api/matches/submit | Server Token | Submit match result |
| GET | /api/leaderboard/global | Public | Global leaderboard |
| GET | /api/leaderboard/nearby | Firebase | Rank neighborhood |

---

## 🎭 Character Classes

### 🏹 Archer — Arjuna Style
- **HP:** 380 | **Armor:** 30 | **Damage:** 65
- **Ability:** Gandiva Release — 5-arrow fan spread
- **Ultimate:** Agneyastra — Fire AOE explosion Astra
- **Role:** High-damage ranged, glass cannon

### ⚒️ Gada Warrior — Bhima Style  
- **HP:** 700 | **Armor:** 80 | **Damage:** 90
- **Ability:** Gada Slam — AOE ground pound with knockback
- **Ultimate:** Vrukodara Fury — 8-second berserker rampage
- **Role:** Frontline tank/bruiser

### 🗡️ Spear Master — Karna Style
- **HP:** 550 | **Armor:** 60 | **Damage:** 80
- **Ability:** Spear Throw — piercing projectile
- **Ultimate:** Shakti — instakill on nearest enemy (costs dharma)
- **Role:** Balanced melee/ranged hybrid

### 🙏 Support — Krishna-Inspired
- **HP:** 450 | **Armor:** 45 | **Damage:** 45
- **Ability:** Divine Blessing — AOE team heal
- **Ultimate:** Vishwaroopa — team dharma boost + enemy reveal
- **Role:** Healer/buffer, highest dharma gains

### 👑 Commander — Duryodhana Type
- **HP:** 800 | **Armor:** 100 | **Damage:** 75
- **Ability:** Iron Will — 200-damage absorption shield
- **Ultimate:** Kaurava War Cry — inspire allies + fear enemies
- **Role:** Team leader, objective controller

---

## ⚖️ Dharma System

The **Dharma Point** system (0–100) affects your power in battle:

| Dharma Level | Effect |
|---|---|
| 70–100 (High) | +15% damage, +5 rank points per match, Ultimate charges faster |
| 30–70 (Neutral) | No modifier |
| 0–30 (Low/Adharma) | -10% damage, -5 rank points, Ultimate costs more |

**Gaining Dharma:** Killing enemies, healing allies, match wins, assist kills  
**Losing Dharma:** Using Shakti ultimate, Berserker Fury, team kills (if enabled)

---

## 🌍 Map Design — Kurukshetra Battlefield

```
                        [KAURAVA BASE]
                         🏯 Command Tower
                    Elephant Zone   Chariot Path
              ╔═══════════════════════════════════╗
              ║    🌲        ⚔️ CENTER FIELD      ║
              ║  Forest   ════════════════════    ║
              ║ Ambush    ════════════════════    ║
              ║           War Camp (Neutral)      ║
              ║    Chariot Path ──────────────    ║
              ║  🌲        ⚔️ SOUTH FIELD        ║
              ╚═══════════════════════════════════╝
                    Elephant Zone   Chariot Path
                         🏯 Command Tower
                        [PANDAVA BASE]
```

**Zone Descriptions:**
- **Command Towers (Bases):** Destroyable. Triggers instant win. Heavily guarded.
- **Chariot Zones:** Speed boost lanes. Archers deal +20% damage here.
- **Elephant Zones:** Large NPC war elephants with AoE trample ability.
- **Forest Ambush:** Reduced visibility. Great for Support and Spear Master.
- **War Camp (Neutral):** Capture for team-wide armor buff (+20 armor, 2 min).
- **Open Fields:** Main combat zones optimized for large-scale 50-player battles.

---

## 🌐 Multiplayer Architecture

```
Mobile Client (Unity + Photon Fusion)
        │
        ├─ Input → Fusion Server (Server Authoritative)
        │         ├─ Movement Validation
        │         ├─ Damage Calculation
        │         ├─ Lag Compensation (60-tick)
        │         └─ Anti-cheat Validation
        │
        └─ REST API → Node.js Backend (AWS EC2)
                     ├─ Firebase Auth Verification
                     ├─ Player Profiles (MongoDB Atlas)
                     ├─ Match History Storage
                     ├─ Leaderboard (Redis Cache)
                     └─ Shop / Battle Pass
```

**Performance Targets (4GB RAM Android):**
- 60 FPS in open field combat
- < 100ms input latency (Asia servers)
- Object pooling for arrows, particles, hit effects
- Dynamic LOD on player models (5 levels)
- URP with mobile-optimized shaders

---

## 💰 Monetization (No Pay-to-Win)

| Item | Price | Type |
|------|-------|------|
| Arjuna Mythological Skin | 480 gems | Cosmetic |
| Karna Golden Armor | 720 gems | Cosmetic |
| Agneyastra Trail Effect | 240 gems | Weapon Effect |
| Victory Dance — Tandava | 160 gems | Emote |
| **Battle Pass: 18 Days of War** | 800 gems | Tier Rewards |
| Gem Pack (600) | ₹499 / $5.99 | Premium Currency |
| Gem Pack (3000+500) | ₹1999 / $24.99 | Premium Currency |

**Battle Pass — 18 Days of War:**
Themed around the 18-day Kurukshetra war. 18 tiers of purely cosmetic rewards.
No power advantages. Season resets every 3 months.

---

## 📅 6-Month Development Roadmap

| Month | Phase | Milestones |
|-------|-------|-----------|
| 1 | Pre-Production | Game design doc, art style bible, tech architecture, team setup |
| 2 | Prototype | Player controller, basic combat, 1 class, single-player test scene |
| 3 | Multiplayer Integration | Photon Fusion integration, 5-player test, network sync, basic UI |
| 4 | Content & Systems | All 5 classes, Dharma system, map design, backend APIs |
| 5 | Alpha | 20-player internal test, anti-cheat, matchmaking, performance optimization |
| 6 | Beta | 50-player external beta, monetization, leaderboards, submission prep |

---

## ☁️ AWS Cloud Architecture

```
                      CloudFront CDN (game assets)
                              │
          ┌───────────────────┼───────────────────┐
          │                   │                   │
      EC2 Auto Scaling     MongoDB Atlas      ElastiCache
      (Node.js Backend)    (Player Data)      (Redis - Leaderboard)
          │
      Application Load Balancer
          │
      ┌───┴───┐
      EC2 #1   EC2 #2   ... (auto-scale up to 1M players)
```

**Scaling Strategy:**
- Horizontal scaling via EC2 Auto Scaling Groups
- MongoDB Atlas M30+ for production (sharded for 1M+ players)
- Redis cluster for leaderboard reads (< 1ms)
- Photon Fusion Cloud: 1000 CCU = ~20 active 50-player matches

---

## 🔒 Anti-Cheat Measures

1. **Server-Authoritative Movement** — Client can't teleport
2. **Damage Rate Limiting** — Server rejects > 10 damage events/second
3. **Range Validation** — Melee attacks validated server-side
4. **Suspicious Flag System** — Match stats flagged if > 80 kills or impossible damage
5. **Firebase Token Validation** — Every API request requires valid auth
6. **Server Token Auth** — Match submission uses secret server token

---

## 📦 Unity Package Dependencies

Add to `Packages/manifest.json` or install via Package Manager:

```json
{
  "dependencies": {
    "com.unity.render-pipelines.universal": "14.0.9",
    "com.unity.inputsystem": "1.7.0",
    "com.unity.textmeshpro": "3.0.9",
    "com.unity.cinemachine": "2.9.7",
    "com.unity.addressables": "1.21.19"
  }
}
```

**Third-party (manual install):**
- Photon Fusion 2: https://www.photonengine.com/fusion
- Firebase Unity SDK: https://firebase.google.com/docs/unity/setup

---

## 👨‍💻 Contributing

Built with the vision of bringing the greatest war epic to mobile gaming.
PRs welcome for: new character abilities, map zones, bug fixes, performance improvements.

---

*Jai Dharma! ⚔️🙏*
