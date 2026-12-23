$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if (!(Test-Path wwwroot/index.html)) {
    Push-Location web
    try {
        npm.cmd ci
        if ($LASTEXITCODE) { throw 'npm ci failed' }
        npm.cmd run build
        if ($LASTEXITCODE) { throw 'Vue build failed' }
    } finally { Pop-Location }
}
New-Item -ItemType Directory -Force .local | Out-Null
if (!(Test-Path .local/password)) {
    [System.Guid]::NewGuid().ToString('N') | Set-Content -Encoding ascii .local/password
}
$env:POSTGRES_PASSWORD = (Get-Content .local/password -Raw).Trim()
$existing = docker ps -a --filter 'name=^/mes-studio-db$' --format '{{.Names}}'
if ($LASTEXITCODE) { throw 'Start Docker Desktop first' }
if ($existing) { docker start mes-studio-db }
else { docker run -d --name mes-studio-db -e POSTGRES_PASSWORD -e POSTGRES_DB=mes_studio -p 127.0.0.1:55438:5432 -v mes-studio-data:/var/lib/postgresql/data postgres:17-alpine }
if ($LASTEXITCODE) { throw 'Database startup failed' }
for ($i=0; $i -lt 40; $i++) {
    docker exec mes-studio-db pg_isready -h 127.0.0.1 -U postgres -d mes_studio | Out-Null
    if (!$LASTEXITCODE) { break }
    Start-Sleep -Seconds 1
}
$env:ConnectionStrings__Default="Host=127.0.0.1;Port=55438;Database=mes_studio;Username=postgres;Password=$env:POSTGRES_PASSWORD"
if (!(Test-Path .local/login)) { ("Aa1!" + [Guid]::NewGuid().ToString("N")) | Set-Content -Encoding ascii .local/login }
$env:MES_BOOTSTRAP = (Get-Content .local/login -Raw).Trim()
try {
    dotnet build Mes.sln -m:1
    if ($LASTEXITCODE) { throw "Build failed" }
    dotnet src/Mes.DbMigrator/bin/Debug/net10.0/Mes.DbMigrator.dll
    if ($LASTEXITCODE) { throw "Migration failed" }
    dotnet src/Mes.HttpApi.Host/bin/Debug/net10.0/Mes.HttpApi.Host.dll --urls http://127.0.0.1:5310
}
finally {
    Remove-Item Env:POSTGRES_PASSWORD
    Remove-Item Env:MES_BOOTSTRAP
    Remove-Item Env:ConnectionStrings__Default
}
