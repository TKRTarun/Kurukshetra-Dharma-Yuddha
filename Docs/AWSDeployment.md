# AWS Deployment Guide
# Kurukshetra: Dharma Yuddha Backend
# ─────────────────────────────────────────────

## Architecture Overview
```
Internet
    │
    ▼
Route 53 (DNS)
    │
    ▼
CloudFront (CDN for static assets)
    │
    ▼
Application Load Balancer (HTTPS :443)
    │
    ├──► EC2 Auto Scaling Group
    │    ├── t3.medium (Node.js #1) :3000
    │    ├── t3.medium (Node.js #2) :3000
    │    └── ... (scales to demand)
    │
    ├──► MongoDB Atlas (M30 cluster, Mumbai region)
    │    └── 3-node replica set, auto-backup
    │
    └──► ElastiCache Redis (r6g.large)
         └── Leaderboard caching, session store
```

## Step 1: EC2 Setup

```bash
# Launch EC2 instance (Ubuntu 22.04 LTS, t3.medium for prod)
# Security Group: Allow port 3000 from ALB only, 22 from your IP

# Connect via SSH
ssh -i your-key.pem ubuntu@your-ec2-ip

# Install Node.js 18
curl -fsSL https://deb.nodesource.com/setup_18.x | sudo -E bash -
sudo apt-get install -y nodejs

# Install PM2 (process manager)
sudo npm install -g pm2

# Clone your repo
git clone https://github.com/yourusername/kurukshetra-backend.git
cd kurukshetra-backend/Backend

# Install dependencies
npm install --production

# Set up environment
cp .env.template .env
nano .env  # Fill in your values

# Start with PM2
pm2 start src/server.js --name "kurukshetra-api" --instances 2 --exec-mode cluster
pm2 startup  # Auto-restart on reboot
pm2 save
```

## Step 2: MongoDB Atlas

```
1. Go to https://cloud.mongodb.com
2. Create cluster:
   - Provider: AWS
   - Region: ap-south-1 (Mumbai) — closest to India/Asia players
   - Tier: M10 (dev) → M30 (production, supports 1M+ docs)
   
3. Security → Network Access → Add IP:
   - Your EC2 Elastic IP
   - Your development IP
   
4. Security → Database Access → Create user:
   - Username: kurukshetra_app
   - Password: [generate strong password]
   - Role: readWrite on kurukshetra database

5. Connect → Copy connection string → paste in .env MONGODB_URI
```

### MongoDB Indexes (Run once in Atlas UI or mongosh)
```javascript
// Player indexes
db.players.createIndex({ firebaseUid: 1 }, { unique: true });
db.players.createIndex({ username: 1 }, { unique: true });
db.players.createIndex({ rankPoints: -1 });
db.players.createIndex({ "stats.totalKills": -1 });
db.players.createIndex({ createdAt: 1 }, { expireAfterSeconds: 0 }); // For TTL if needed

// Match indexes
db.matches.createIndex({ matchId: 1 }, { unique: true });
db.matches.createIndex({ startedAt: -1 });
db.matches.createIndex({ "pandavasPlayers.playerId": 1 });
db.matches.createIndex({ "kauravaPlayers.playerId": 1 });

// Compound index for history queries
db.matches.createIndex({
  "pandavasPlayers.playerId": 1,
  startedAt: -1
});
```

## Step 3: Application Load Balancer

```
1. EC2 → Load Balancers → Create ALB
2. Scheme: Internet-facing
3. Listeners:
   - HTTP :80 → Redirect to HTTPS
   - HTTPS :443 → Forward to target group
4. Target Group:
   - Protocol: HTTP
   - Port: 3000
   - Health check: GET /health
   - Healthy threshold: 2
   - Interval: 30s

5. SSL Certificate:
   - Use AWS Certificate Manager (ACM)
   - Request certificate for: api.kurukshetra.game
   - Validate via DNS (add CNAME to Route 53)
```

## Step 4: Auto Scaling

```
1. Create Launch Template (not Configuration):
   - AMI: Your configured Ubuntu AMI
   - Instance type: t3.medium
   - User data (startup script):
   
#!/bin/bash
cd /home/ubuntu/kurukshetra-backend/Backend
npm install --production
pm2 start src/server.js --name kurukshetra-api --instances max --exec-mode cluster
pm2 save

2. Create Auto Scaling Group:
   - Min: 2, Desired: 2, Max: 20
   - Scaling policy: Target tracking
     - Metric: ALBRequestCountPerTarget
     - Target: 1000 requests per minute per instance
   - Health check: ELB (not EC2)
```

## Step 5: Redis (ElastiCache)

```bash
# Create ElastiCache Redis cluster
# - Engine: Redis 7.x
# - Node type: cache.r6g.large (for production)
# - Multi-AZ: Yes (for HA)
# - Subnet: Same VPC as EC2

# Update .env
REDIS_URL=redis://your-elasticache-endpoint:6379

# Usage in Node.js (leaderboard caching)
# npm install redis
const redis = require('redis');
const client = redis.createClient({ url: process.env.REDIS_URL });
await client.connect();

// Cache leaderboard for 5 minutes
await client.setEx('leaderboard:global:s1', 300, JSON.stringify(leaderboard));
const cached = await client.get('leaderboard:global:s1');
```

## Step 6: CloudFront (Asset CDN)

```
1. Create S3 bucket: kurukshetra-assets
2. Upload game assets (images, audio preview, marketing materials)
3. Create CloudFront distribution:
   - Origin: S3 bucket
   - Cache TTL: 86400 (1 day)
   - Price class: Use all edge locations
   - Custom domain: assets.kurukshetra.game
```

## Step 7: CI/CD with GitHub Actions

```yaml
# .github/workflows/deploy.yml
name: Deploy Backend
on:
  push:
    branches: [main]
    paths: ['Backend/**']

jobs:
  deploy:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v3
      
      - name: Deploy to EC2
        uses: appleboy/ssh-action@master
        with:
          host: ${{ secrets.EC2_HOST }}
          username: ubuntu
          key: ${{ secrets.EC2_SSH_KEY }}
          script: |
            cd /home/ubuntu/kurukshetra-backend
            git pull origin main
            cd Backend
            npm install --production
            pm2 restart kurukshetra-api
            pm2 save
```

## Estimated Monthly AWS Costs

| Service | Config | Cost/mo |
|---------|--------|---------|
| EC2 (2x t3.medium) | On-Demand | ~$130 |
| MongoDB Atlas M30 | 2vCPU, 8GB | ~$175 |
| ALB | Standard | ~$25 |
| ElastiCache r6g.large | 1 node | ~$110 |
| Route 53 | Hosted zone | ~$1 |
| CloudFront | 1TB transfer | ~$85 |
| **Total** | | **~$526/mo** |

For 1M players scale:
- EC2: Auto-scale to 20+ instances
- MongoDB Atlas: Upgrade to M80+ with sharding
- Redis: Cluster mode (3+ nodes)
- Est cost: ~$3,000–8,000/mo depending on CCU

## Security Checklist
- [ ] EC2 security group: only ALB → port 3000, your IP → port 22
- [ ] MongoDB: IP whitelist only EC2 IPs
- [ ] Secrets in AWS Secrets Manager (not .env in production)
- [ ] Enable AWS WAF on ALB (SQL injection, DDoS protection)
- [ ] Enable CloudTrail for audit logs
- [ ] S3 bucket: Block all public access (serve via CloudFront only)
- [ ] Enable AWS Shield Standard (free DDoS protection)
