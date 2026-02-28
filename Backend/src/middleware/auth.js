const admin = require('firebase-admin');

// Initialize Firebase Admin (only once)
if (!admin.apps.length) {
    admin.initializeApp({
        credential: admin.credential.cert({
            projectId: process.env.FIREBASE_PROJECT_ID,
            clientEmail: process.env.FIREBASE_CLIENT_EMAIL,
            privateKey: process.env.FIREBASE_PRIVATE_KEY?.replace(/\\n/g, '\n')
        })
    });
}

/**
 * Middleware: Verify Firebase ID token from mobile client
 * Adds req.user = { uid, email, name }
 */
const verifyFirebaseToken = async (req, res, next) => {
    const authHeader = req.headers.authorization;
    if (!authHeader?.startsWith('Bearer ')) {
        return res.status(401).json({ error: 'No token provided' });
    }

    const token = authHeader.substring(7);
    try {
        const decoded = await admin.auth().verifyIdToken(token);
        req.user = { uid: decoded.uid, email: decoded.email, name: decoded.name };
        next();
    } catch (err) {
        console.error('[Auth] Firebase token verification failed:', err.message);
        res.status(401).json({ error: 'Invalid or expired token' });
    }
};

/**
 * Middleware: Verify internal server-to-server token (from Photon game server)
 * Used by match submission endpoint
 */
const verifyServerToken = (req, res, next) => {
    const token = req.headers['x-server-token'];
    if (!token || token !== process.env.SERVER_SECRET_TOKEN) {
        console.warn('[Auth] Invalid server token from:', req.ip);
        return res.status(403).json({ error: 'Forbidden: Invalid server token' });
    }
    next();
};

/**
 * Middleware: Check if player is banned
 */
const checkBanStatus = async (req, res, next) => {
    const { Player } = require('../models');
    const player = await Player.findOne({ firebaseUid: req.user.uid });

    if (!player) return res.status(404).json({ error: 'Player not found' });

    if (player.isBanned) {
        const now = new Date();
        if (!player.banExpiry || player.banExpiry > now) {
            return res.status(403).json({
                error: 'Account banned',
                reason: player.banReason,
                expiry: player.banExpiry
            });
        }
        // Auto-unban if expired
        player.isBanned = false;
        player.banReason = null;
        player.banExpiry = null;
        await player.save();
    }

    req.player = player;
    next();
};

module.exports = { verifyFirebaseToken, verifyServerToken, checkBanStatus };
