const mongoose = require('mongoose');

// ─────────────────────────────────────────────────────────────────────────────
// PLAYER MODEL
// ─────────────────────────────────────────────────────────────────────────────
const playerStatsSchema = new mongoose.Schema({
    totalKills: { type: Number, default: 0 },
    totalDeaths: { type: Number, default: 0 },
    totalAssists: { type: Number, default: 0 },
    totalMatches: { type: Number, default: 0 },
    totalWins: { type: Number, default: 0 },
    totalLosses: { type: Number, default: 0 },
    averageDharmaScore: { type: Number, default: 50 },
    highestKillstreak: { type: Number, default: 0 },
    favoriteClass: { type: String, enum: ['Archer', 'GadaWarrior', 'SpearMaster', 'Support', 'Commander'], default: 'Archer' },
    kdRatio: { type: Number, default: 0 },
    winRate: { type: Number, default: 0 }
}, { _id: false });

const inventoryItemSchema = new mongoose.Schema({
    itemId: { type: String, required: true },
    itemType: { type: String, enum: ['skin', 'weapon_effect', 'emote', 'banner'], required: true },
    itemName: { type: String, required: true },
    acquiredAt: { type: Date, default: Date.now },
    isEquipped: { type: Boolean, default: false }
}, { _id: false });

const playerSchema = new mongoose.Schema({
    firebaseUid: { type: String, required: true, unique: true, index: true },
    username: { type: String, required: true, unique: true, minlength: 3, maxlength: 20, trim: true },
    email: { type: String, required: true, unique: true, lowercase: true, trim: true },

    // Profile
    displayName: { type: String, maxlength: 30 },
    avatar: { type: String, default: 'default_avatar' },
    level: { type: Number, default: 1, min: 1, max: 100 },
    xp: { type: Number, default: 0 },
    xpToNextLevel: { type: Number, default: 1000 },

    // Ranking
    rankPoints: { type: Number, default: 1000 },
    rank: {
        type: String,
        enum: ['Soldier', 'Warrior', 'Kshatriya', 'Maharathi', 'Chakravyuha', 'Maharaja'],
        default: 'Soldier'
    },
    season: { type: Number, default: 1 },

    // Stats
    stats: { type: playerStatsSchema, default: {} },

    // Inventory (cosmetics only)
    inventory: [inventoryItemSchema],
    gems: { type: Number, default: 0 }, // Premium currency
    gold: { type: Number, default: 500 }, // In-game currency

    // Battle Pass
    battlePassActive: { type: Boolean, default: false },
    battlePassTier: { type: Number, default: 0, max: 18 },
    battlePassExpiry: { type: Date },

    // Preferences
    selectedClass: { type: String, default: 'Archer' },
    selectedTeamPreference: { type: String, enum: ['Pandavas', 'Kauravas', 'Any'], default: 'Any' },

    // Account
    isActive: { type: Boolean, default: true },
    isBanned: { type: Boolean, default: false },
    banReason: String,
    banExpiry: Date,
    lastLoginAt: { type: Date, default: Date.now },
    createdAt: { type: Date, default: Date.now }
}, {
    timestamps: true,
    toJSON: { virtuals: true },
    toObject: { virtuals: true }
});

// Virtuals
playerSchema.virtual('kdRatio').get(function () {
    return this.stats.totalDeaths > 0
        ? (this.stats.totalKills / this.stats.totalDeaths).toFixed(2)
        : this.stats.totalKills;
});

playerSchema.virtual('winRate').get(function () {
    return this.stats.totalMatches > 0
        ? ((this.stats.totalWins / this.stats.totalMatches) * 100).toFixed(1)
        : 0;
});

// Indexes
playerSchema.index({ rankPoints: -1 });
playerSchema.index({ 'stats.totalKills': -1 });
playerSchema.index({ username: 'text' });

// Methods
playerSchema.methods.addXP = function (amount) {
    this.xp += amount;
    while (this.xp >= this.xpToNextLevel) {
        this.xp -= this.xpToNextLevel;
        this.level = Math.min(this.level + 1, 100);
        this.xpToNextLevel = Math.floor(this.xpToNextLevel * 1.15);
    }
};

playerSchema.methods.updateRank = function () {
    const thresholds = [
        { min: 0, rank: 'Soldier' },
        { min: 1200, rank: 'Warrior' },
        { min: 1500, rank: 'Kshatriya' },
        { min: 2000, rank: 'Maharathi' },
        { min: 2800, rank: 'Chakravyuha' },
        { min: 3500, rank: 'Maharaja' }
    ];
    for (let i = thresholds.length - 1; i >= 0; i--) {
        if (this.rankPoints >= thresholds[i].min) {
            this.rank = thresholds[i].rank;
            break;
        }
    }
};

const Player = mongoose.model('Player', playerSchema);

// ─────────────────────────────────────────────────────────────────────────────
// MATCH MODEL
// ─────────────────────────────────────────────────────────────────────────────
const playerMatchStatsSchema = new mongoose.Schema({
    playerId: { type: mongoose.Schema.Types.ObjectId, ref: 'Player', required: true },
    username: String,
    team: { type: String, enum: ['Pandavas', 'Kauravas'], required: true },
    characterClass: String,
    kills: { type: Number, default: 0 },
    deaths: { type: Number, default: 0 },
    assists: { type: Number, default: 0 },
    damage: { type: Number, default: 0 },
    healing: { type: Number, default: 0 },
    dharmaScore: { type: Number, default: 50 },
    astrasFired: { type: Number, default: 0 },
    longestKillstreak: { type: Number, default: 0 },
    xpEarned: { type: Number, default: 0 },
    rankPointsChange: { type: Number, default: 0 }
}, { _id: false });

const matchSchema = new mongoose.Schema({
    matchId: { type: String, unique: true, required: true, index: true },
    sessionName: String,
    region: { type: String, default: 'asia' },
    gameVersion: String,

    // Teams
    pandavasPlayers: [playerMatchStatsSchema],
    kauravaPlayers: [playerMatchStatsSchema],

    // Results
    winner: { type: String, enum: ['Pandavas', 'Kauravas', 'Draw'], required: true },
    winCondition: {
        type: String,
        enum: ['BaseDestroyed', 'CommanderKilled', 'TimeExpired'],
        required: true
    },

    pandavasKills: { type: Number, default: 0 },
    kauravaKills: { type: Number, default: 0 },

    // Timing
    startedAt: { type: Date, required: true },
    endedAt: { type: Date, required: true },
    durationSeconds: { type: Number, required: true },

    // Map
    mapName: { type: String, default: 'Kurukshetra' },

    // Anti-cheat flags
    flaggedForReview: { type: Boolean, default: false },
    flagReason: String
}, {
    timestamps: true
});

matchSchema.index({ startedAt: -1 });
matchSchema.index({ 'pandavasPlayers.playerId': 1 });
matchSchema.index({ 'kauravaPlayers.playerId': 1 });

const Match = mongoose.model('Match', matchSchema);

// ─────────────────────────────────────────────────────────────────────────────
// LEADERBOARD MODEL (Cached/Updated Periodically)
// ─────────────────────────────────────────────────────────────────────────────
const leaderboardEntrySchema = new mongoose.Schema({
    rank: { type: Number, required: true },
    playerId: { type: mongoose.Schema.Types.ObjectId, ref: 'Player', required: true },
    username: { type: String, required: true },
    displayName: String,
    avatar: String,
    rankPoints: { type: Number, required: true },
    playerRank: String,
    totalKills: Number,
    totalWins: Number,
    winRate: Number,
    kdRatio: Number,
    season: { type: Number, required: true }
}, { _id: false });

const leaderboardSchema = new mongoose.Schema({
    season: { type: Number, required: true },
    type: { type: String, enum: ['global', 'weekly', 'kills', 'dharma'], required: true },
    entries: [leaderboardEntrySchema],
    updatedAt: { type: Date, default: Date.now }
});

leaderboardSchema.index({ season: 1, type: 1 }, { unique: true });

const Leaderboard = mongoose.model('Leaderboard', leaderboardSchema);

// ─────────────────────────────────────────────────────────────────────────────
// SHOP ITEM MODEL
// ─────────────────────────────────────────────────────────────────────────────
const shopItemSchema = new mongoose.Schema({
    itemId: { type: String, unique: true, required: true },
    name: { type: String, required: true },
    description: String,
    type: { type: String, enum: ['skin', 'weapon_effect', 'emote', 'banner', 'battle_pass'], required: true },
    rarity: { type: String, enum: ['Common', 'Rare', 'Epic', 'Legendary', 'Divine'], default: 'Common' },
    gemPrice: { type: Number, default: 0 },
    goldPrice: { type: Number, default: 0 },
    previewImage: String,
    isActive: { type: Boolean, default: true },
    isPremiumOnly: { type: Boolean, default: false },
    limitedUntil: Date,
    tags: [String]
}, { timestamps: true });

const ShopItem = mongoose.model('ShopItem', shopItemSchema);

module.exports = { Player, Match, Leaderboard, ShopItem };
