#!/usr/bin/env bash
set -eu
cd "$(dirname "$0")"
if ! command -v dotnet >/dev/null && test -f /workspace/.cp6/env.sh; then source /workspace/.cp6/env.sh; fi
if ! test -f wwwroot/index.html; then (cd web && npm ci && npm run build); fi
umask 077
mkdir -p .local
if ! test -s .local/password; then openssl rand -hex 24 > .local/password; fi
export POSTGRES_PASSWORD=$(cat .local/password)
if docker inspect mes-studio-db >/dev/null 2>&1; then
  docker start mes-studio-db >/dev/null
else
  docker run -d --name mes-studio-db -e POSTGRES_PASSWORD -e POSTGRES_DB=mes_studio -p 127.0.0.1:55438:5432 -v mes-studio-data:/var/lib/postgresql/data postgres:17-alpine >/dev/null
fi
for i in {1..40}; do
  if docker exec mes-studio-db pg_isready -h 127.0.0.1 -U postgres -d mes_studio >/dev/null; then break; fi
  sleep 1
done
export ConnectionStrings__Default="Host=127.0.0.1;Port=55438;Database=mes_studio;Username=postgres;Password=$POSTGRES_PASSWORD"
unset POSTGRES_PASSWORD
if ! test -s .local/login; then printf "Aa1!%s" "$(openssl rand -hex 10)" > .local/login; fi
export MES_BOOTSTRAP=$(cat .local/login)
dotnet build Mes.sln -m:1
dotnet src/Mes.DbMigrator/bin/Debug/net10.0/Mes.DbMigrator.dll
unset MES_BOOTSTRAP
exec dotnet src/Mes.HttpApi.Host/bin/Debug/net10.0/Mes.HttpApi.Host.dll --urls http://127.0.0.1:5310
