# VU-NOSQL-PROJECT

Chess platform with live games and puzzles.

- Backend: ASP.NET Core API (`backend/`), using MongoDB, Redis and ClickHouse
- Frontend: React + Vite (`frontend/`)

## Requirements

- Docker with Docker Compose
- .NET 10 SDK
- Node.js 24 and npm
- `curl` and `zstd` (for the Lichess data)

## Running

Run all commands from the repository root.

### 1. Databases

```bash
docker compose up -d mongo redis clickhouse
```

### 2. API

```bash
cd backend/src/Chess.Api
dotnet run
```

API: http://localhost:5000  
Swagger: http://localhost:5000/swagger

The databases must be running before you start the API.

### 3. Data (first run only)

```bash
mkdir -p data/chess-openings

# Openings
for f in a b c d e; do curl -so data/chess-openings/$f.tsv https://raw.githubusercontent.com/lichess-org/chess-openings/master/$f.tsv; done
dotnet run --project backend/src/Chess.Import -- openings data/chess-openings

# Puzzles (~250 MB download)
curl -o data/lichess_db_puzzle.csv.zst https://database.lichess.org/lichess_db_puzzle.csv.zst
zstd -d data/lichess_db_puzzle.csv.zst
dotnet run --project backend/src/Chess.Import -- puzzles data/lichess_db_puzzle.csv 100000

# Games
curl -s https://database.lichess.org/standard/lichess_db_standard_rated_2026-10.pgn.zst | zstd -dc | head -c 5M > data/lichess_games.pgn
dotnet run --project backend/src/Chess.Import -- games data/lichess_games.pgn 1000

# Test users and games
dotnet run --project backend/src/Chess.Import -- seed
```

Test users (password `password` for all):

| User | Role |
|---|---|
| alice | admin |
| bob, carol, dave | user |

### 4. Frontend

```bash
cd frontend
npm install
npm run dev
```

Open http://localhost:5173.

To play a game, log in as two different users: one in a normal window, one in a private window.

## Stopping

- API and frontend: `Ctrl+C`
- Databases: `docker compose stop` (keeps data) or `docker compose down -v` (deletes data)
