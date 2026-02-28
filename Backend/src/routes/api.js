// ─────────────────────────────────────────────────────────────────────────────
// PLAYER ROUTES — /api/players
// ─────────────────────────────────────────────────────────────────────────────
const express = require('express');
const router = express.Router();
const { Player, Match } = require('../models');
const { verifyFirebaseToken } = require('../middleware/auth');

// GET /api/players/me — Get own profile
router.get('/me', verifyFirebaseToken, async (req, res) => {
    try {
        const player = await Player.findOne({ firebaseUid: req.user.uid }).lean();
        if (!player) return res.status(404).json({ error: 'Player not found' });
        res.json({ player });
    } catch (err) {
        res.status(500).json({ error: err.message });
    }
});

// POST /api/players/register — Create player profile after Firebase auth
router.post('/register', verifyFirebaseToken, async (req, res) => {
    try {
        const { username, displayName } = req.body;
        if (!username) return res.status(400).json({ error: 'Username required' });

        // Check uniqueness
        const exists = await Player.findOne({ username });
        if (exists) return res.status(409).json({ error: 'Username already taken' });

        const player = await Player.create({
            firebaseUid: req.user.uid,
            email: req.user.email,
            username: username.toLowerCase().trim(),
            displayName: displayName || username
        });

        res.status(201).json({ player });
    } catch (err) {
        if (err.code === 11000) return res.status(409).json({ error: 'Username or email already exists' });
        res.status(500).json({ error: err.message });
    }
});

// GET /api/players/:username — Public profile
router.get('/:username', async (req, res) => {
    try {
        const player = await Player.findOne(
            { username: req.params.username.toLowerCase() },
            '-email -firebaseUid -inventory'
        ).lean();
        if (!player) return res.status(404).json({ error: 'Player not found' });
        res.json({ player });
    } catch (err) {
        res.status(500).json({ error: err.message });
    }
});

// PUT /api/players/me — Update profile
router.put('/me', verifyFirebaseToken, async (req, res) => {
    try {
        const allowed = ['displayName', 'avatar', 'selectedClass', 'selectedTeamPreference'];
        const updates = {};
        allowed.forEach(field => {
            if (req.body[field] !== undefined) updates[field] = req.body[field];
        });

        const player = await Player.findOneAndUpdate(
            { firebaseUid: req.user.uid },
            { $set: updates },
            { new: true, lean: true }
        );
        res.json({ player });
    } catch (err) {
        res.status(500).json({ error: err.message });
    }
});

// GET /api/players/me/history — Match history
router.get('/me/history', verifyFirebaseToken, async (req, res) => {
    try {
        const player = await Player.findOne({ firebaseUid: req.user.uid });
        if (!player) return res.status(404).json({ error: 'Player not found' });

        const page = parseInt(req.query.page) || 1;
        const limit = Math.min(parseInt(req.query.limit) || 20, 50);

        const matches = await Match.find({
            $or: [
                { 'pandavasPlayers.playerId': player._id },
                { 'kauravaPlayers.playerId': player._id }
            ]
        })
        .sort({ startedAt: -1 })
        .skip((page - 1) * limit)
        .limit(limit)
        .lean();

        res.json({ matches, page, limit });
    } catch (err) {
        res.status(500).json({ error: err.message });
    }
});

module.exports = router;

// ─────────────────────────────────────────────────────────────────────────────
// MATCH ROUTES — /api/matches (in separate file in production)
// ─────────────────────────────────────────────────────────────────────────────
const matchRouter = express.Router();
const { verifyServerToken } = require('../middleware/auth');

// POST /api/matches/submit — Called by game server after match ends
matchRouter.post('/submit', verifyServerToken, async (req, res) => {
    try {
        const {
            matchId, sessionName, region, gameVersion,
            pandavasPlayers, kauravaPlayers,
            winner, winCondition,
            pandavasKills, kauravaKills,
            startedAt, endedAt, durationSeconds
        } = req.body;

        // Prevent duplicate submissions
        const existing = await Match.findOne({ matchId });
        if (existing) return res.status(409).json({ error: 'Match already submitted' });

        // Anti-cheat: validate stats
        const suspiciousPlayer = [...pandavasPlayers, ...kauravaPlayers].find(p =>
            p.kills > 80 || p.damage > 999999 || durationSeconds < 60
        );

        const match = await Match.create({
            matchId, sessionName, region, gameVersion,
            pandavasPlayers, kauravaPlayers,
            winner, winCondition,
            pandavasKills, kauravaKills,
            startedAt: new Date(startedAt),
            endedAt: new Date(endedAt),
            durationSeconds,
            flaggedForReview: !!suspiciousPlayer,
            flagReason: suspiciousPlayer ? `Suspicious stats: ${suspiciousPlayer.username}` : null
        });

        // Update player stats asynchronously
        await updatePlayerStatsAfterMatch(match);

        res.status(201).json({ matchId: match.matchId, flagged: match.flaggedForReview });
    } catch (err) {
        res.status(500).json({ error: err.message });
    }
});

async function updatePlayerStatsAfterMatch(match) {
    const allPlayers = [...match.pandavasPlayers, ...match.kauravaPlayers];

    for (const pData of allPlayers) {
        const isWinner = pData.team === match.winner;
        const xpEarned = calculateXP(pData, isWinner);
        const rpChange = calculateRankPoints(pData, isWinner);

        await Player.findByIdAndUpdate(pData.playerId, {
            $inc: {
                xp: xpEarned,
                rankPoints: rpChange,
                'stats.totalKills': pData.kills,
                'stats.totalDeaths': pData.deaths,
                'stats.totalAssists': pData.assists,
                'stats.totalMatches': 1,
                'stats.totalWins': isWinner ? 1 : 0,
                'stats.totalLosses': isWinner ? 0 : 1
            }
        });
    }
}

function calculateXP(stats, isWinner) {
    return (stats.kills * 50) + (stats.assists * 20) + (isWinner ? 300 : 100)
        + Math.floor(stats.dharmaScore * 2);
}

function calculateRankPoints(stats, isWinner) {
    const base = isWinner ? 25 : -15;
    const killBonus = Math.floor(stats.kills * 1.5);
    const dharmaBonus = stats.dharmaScore > 70 ? 5 : stats.dharmaScore < 30 ? -5 : 0;
    return base + killBonus + dharmaBonus;
}

module.exports.matchRouter = matchRouter;

// ─────────────────────────────────────────────────────────────────────────────
// LEADERBOARD ROUTES — /api/leaderboard
// ─────────────────────────────────────────────────────────────────────────────
const lbRouter = express.Router();
const { Leaderboard } = require('../models');

// GET /api/leaderboard/global
lbRouter.get('/global', async (req, res) => {
    try {
        const season = parseInt(req.query.season) || 1;
        const limit = Math.min(parseInt(req.query.limit) || 100, 500);

        let leaderboard = await Leaderboard.findOne({ season, type: 'global' }).lean();

        if (!leaderboard) {
            // Build leaderboard from Player collection
            const players = await Player.find({ isActive: true, isBanned: false })
                .sort({ rankPoints: -1 })
                .limit(limit)
                .lean();

            const entries = players.map((p, i) => ({
                rank: i + 1,
                playerId: p._id,
                username: p.username,
                displayName: p.displayName,
                avatar: p.avatar,
                rankPoints: p.rankPoints,
                playerRank: p.rank,
                totalKills: p.stats.totalKills,
                totalWins: p.stats.totalWins,
                winRate: p.stats.totalMatches > 0
                    ? ((p.stats.totalWins / p.stats.totalMatches) * 100).toFixed(1)
                    : 0,
                season
            }));

            leaderboard = await Leaderboard.create({ season, type: 'global', entries });
        }

        res.json({ leaderboard: leaderboard.entries.slice(0, limit), season });
    } catch (err) {
        res.status(500).json({ error: err.message });
    }
});

// GET /api/leaderboard/nearby — Get players around current user's rank
lbRouter.get('/nearby', verifyFirebaseToken, async (req, res) => {
    try {
        const player = await Player.findOne({ firebaseUid: req.user.uid });
        if (!player) return res.status(404).json({ error: 'Player not found' });

        const above = await Player.find({
            isActive: true, isBanned: false,
            rankPoints: { $gt: player.rankPoints }
        }).sort({ rankPoints: 1 }).limit(5).lean();

        const below = await Player.find({
            isActive: true, isBanned: false,
            rankPoints: { $lt: player.rankPoints }
        }).sort({ rankPoints: -1 }).limit(5).lean();

        res.json({ above, me: player, below });
    } catch (err) {
        res.status(500).json({ error: err.message });
    }
});

module.exports.lbRouter = lbRouter;
