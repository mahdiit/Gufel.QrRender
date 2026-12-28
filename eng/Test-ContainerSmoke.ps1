[CmdletBinding()]
param(
    [string]$ImageTag = "gufel-qrrender:smoke",
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"
$runId = [Guid]::NewGuid().ToString("N").Substring(0, 8)
$createdContainers = [System.Collections.Generic.List[string]]::new()
$createdVolumes = [System.Collections.Generic.List[string]]::new()
$createdNetworks = [System.Collections.Generic.List[string]]::new()

function Assert-DockerSuccess {
    param([string]$Description)
    if ($LASTEXITCODE -ne 0) {
        throw "docker $Description failed with exit code $LASTEXITCODE"
    }
}

function Get-FreePort {
    $listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 0)
    try {
        $listener.Start()
        return ([System.Net.IPEndPoint]$listener.LocalEndpoint).Port
    }
    finally {
        $listener.Stop()
    }
}

function Invoke-Api {
    param(
        [string]$BaseUrl,
        [string]$Method,
        [string]$Path,
        [object]$Body
    )
    $parameters = @{
        Uri = "$BaseUrl$Path"
        Method = $Method
        SkipHttpErrorCheck = $true
        TimeoutSec = 30
    }
    if ($null -ne $Body) {
        $parameters.Body = ($Body | ConvertTo-Json -Depth 12 -Compress)
        $parameters.ContentType = "application/json"
    }
    return Invoke-WebRequest @parameters
}

function Wait-Api {
    param([string]$BaseUrl)
    $deadline = [DateTime]::UtcNow.AddSeconds(90)
    while ([DateTime]::UtcNow -lt $deadline) {
        try {
            $response = Invoke-Api -BaseUrl $BaseUrl -Method Get -Path "/api/templates"
            if ($response.StatusCode -eq 200) {
                return
            }
        }
        catch {
            # Container is still starting.
        }
        Start-Sleep -Milliseconds 500
    }
    throw "API at $BaseUrl did not become ready within 90 seconds."
}

function Assert-Equal {
    param([object]$Actual, [object]$Expected, [string]$Message)
    if ($Actual -ne $Expected) {
        throw "$Message Expected '$Expected' but got '$Actual'."
    }
}

function Copy-Ordered {
    param([System.Collections.Specialized.OrderedDictionary]$Source)
    $copy = [ordered]@{}
    foreach ($key in $Source.Keys) {
        $copy[$key] = $Source[$key]
    }
    return $copy
}

function Assert-SmokeCatalog {
    param([string]$BaseUrl)
    $templates = Invoke-Api -BaseUrl $BaseUrl -Method Get -Path "/api/templates"
    Assert-Equal $templates.StatusCode 200 "GET /api/templates"
    $list = $templates.Content | ConvertFrom-Json
    Assert-Equal @($list).Count 29 "Seeded template count"

    $missing = Invoke-Api -BaseUrl $BaseUrl -Method Get -Path "/api/assets/frame-30"
    Assert-Equal $missing.StatusCode 404 "Fresh catalog frame-30"

    $asset = [ordered]@{
        id = "frame-30"
        graphics = @(
            [ordered]@{
                graphicId = "30"
                code = 30
                graphicData = "<rect x=`"10`" y=`"10`" width=`"80`" height=`"80`" />"
                graphicSize = 100
                topLeft = $null
                topRight = $null
                bottomLeft = $null
            }
        )
    }
    $createAsset = Invoke-Api -BaseUrl $BaseUrl -Method Post -Path "/api/assets" -Body $asset
    Assert-Equal $createAsset.StatusCode 201 "Create frame-30"

    $template = [ordered]@{
        code = 105
        name = "Smoke Preset"
        bodyColor = "#112233"
        frameColor = "#223344"
        ballColor = "#334455"
        backgroundColor = "#FFFFFF"
        quietZonePixel = 60
        quietZoneModules = $null
        frame = 30
        ball = 0
        body = 0
        logo = $null
        bodyColorGradient = $null
        gradientOnEyes = $null
        gradientType = $null
    }
    $createTemplate = Invoke-Api -BaseUrl $BaseUrl -Method Post -Path "/api/templates" -Body $template
    Assert-Equal $createTemplate.StatusCode 201 "Create template 105"

    $updated = Copy-Ordered $template
    $updated.name = "Smoke Updated"
    $updated.bodyColor = "#445566"
    $update = Invoke-Api -BaseUrl $BaseUrl -Method Put -Path "/api/templates/105" -Body $updated
    Assert-Equal $update.StatusCode 204 "Update template 105"

    $ephemeral = Copy-Ordered $template
    $ephemeral.code = 106
    $ephemeral.name = "Ephemeral"
    Assert-Equal (Invoke-Api -BaseUrl $BaseUrl -Method Post -Path "/api/templates" -Body $ephemeral).StatusCode 201 "Create template 106"
    Assert-Equal (Invoke-Api -BaseUrl $BaseUrl -Method Delete -Path "/api/templates/106").StatusCode 204 "Delete template 106"
    Assert-Equal (Invoke-Api -BaseUrl $BaseUrl -Method Get -Path "/api/templates/106").StatusCode 404 "Deleted template 106"

    $render = Invoke-Api -BaseUrl $BaseUrl -Method Get -Path "/QrCode?templateId=105&exportType=Svg&payload=smoke&level=M"
    Assert-Equal $render.StatusCode 200 "Render template 105"
    if ($render.Content -notmatch "<svg") {
        throw "Render response did not contain SVG content."
    }
}

function Assert-PersistedCatalog {
    param([string]$BaseUrl)
    $template = Invoke-Api -BaseUrl $BaseUrl -Method Get -Path "/api/templates/105"
    Assert-Equal $template.StatusCode 200 "GET persisted template 105"
    $detail = $template.Content | ConvertFrom-Json
    Assert-Equal $detail.name "Smoke Updated" "Persisted template name"
    Assert-Equal $detail.bodyColor "#445566" "Persisted template color"

    Assert-Equal (Invoke-Api -BaseUrl $BaseUrl -Method Get -Path "/api/templates/106").StatusCode 404 "Persisted deletion 106"
    Assert-Equal (Invoke-Api -BaseUrl $BaseUrl -Method Get -Path "/api/assets/frame-30").StatusCode 200 "Persisted asset frame-30"

    $render = Invoke-Api -BaseUrl $BaseUrl -Method Get -Path "/QrCode?templateId=105&exportType=Svg&payload=smoke&level=M"
    Assert-Equal $render.StatusCode 200 "Render persisted template 105"
    if ($render.Content -notmatch "<svg") {
        throw "Persisted render response did not contain SVG content."
    }

    $updated = [ordered]@{
        code = 105
        name = "Persisted Again"
        bodyColor = "#778899"
        frameColor = "#223344"
        ballColor = "#334455"
        backgroundColor = "#FFFFFF"
        quietZonePixel = 60
        quietZoneModules = $null
        frame = 30
        ball = 0
        body = 0
        logo = $null
        bodyColorGradient = $null
        gradientOnEyes = $null
        gradientType = $null
    }
    Assert-Equal (Invoke-Api -BaseUrl $BaseUrl -Method Put -Path "/api/templates/105" -Body $updated).StatusCode 204 "Post-replacement update"
    $afterUpdate = (Invoke-Api -BaseUrl $BaseUrl -Method Get -Path "/api/templates/105").Content | ConvertFrom-Json
    Assert-Equal $afterUpdate.name "Persisted Again" "Post-replacement update persisted"
}

try {
    if (-not $SkipBuild) {
        & docker build -f Gufel.QrRender.Api/Dockerfile -t $ImageTag .
        Assert-DockerSuccess "build"
    }

    # SQLite with a named volume at /data
    $sqliteContainer1 = "qrrender-smoke-sqlite-$runId-a"
    $sqliteContainer2 = "qrrender-smoke-sqlite-$runId-b"
    $sqliteVolume = "qrrender-smoke-sqlite-$runId-data"
    $createdContainers.Add($sqliteContainer1)
    $createdContainers.Add($sqliteContainer2)
    $createdVolumes.Add($sqliteVolume)
    & docker volume create $sqliteVolume | Out-Null
    Assert-DockerSuccess "volume create"
    $port = Get-FreePort
    & docker run -d --name $sqliteContainer1 -p "127.0.0.1:$($port):8080" -v "${sqliteVolume}:/data" $ImageTag | Out-Null
    Assert-DockerSuccess "run sqlite 1"
    $baseUrl = "http://127.0.0.1:$port"
    Wait-Api $baseUrl
    Assert-SmokeCatalog $baseUrl
    & docker rm -f $sqliteContainer1 | Out-Null
    Assert-DockerSuccess "remove sqlite 1"
    $port = Get-FreePort
    & docker run -d --name $sqliteContainer2 -p "127.0.0.1:$($port):8080" -v "${sqliteVolume}:/data" $ImageTag | Out-Null
    Assert-DockerSuccess "run sqlite 2"
    $baseUrl = "http://127.0.0.1:$port"
    Wait-Api $baseUrl
    Assert-PersistedCatalog $baseUrl
    & docker rm -f $sqliteContainer2 | Out-Null
    Assert-DockerSuccess "remove sqlite 2"
    & docker volume rm $sqliteVolume | Out-Null
    Assert-DockerSuccess "remove sqlite volume"
    Write-Host "SQLite container smoke test passed."

    # PostgreSQL 18 service with the same API image
    $network = "qrrender-smoke-$runId-net"
    $pgContainer = "qrrender-smoke-pg-$runId"
    $pgVolume = "qrrender-smoke-pg-$runId-data"
    $apiContainer1 = "qrrender-smoke-pg-api-$runId-a"
    $apiContainer2 = "qrrender-smoke-pg-api-$runId-b"
    $pgPassword = "smoke-$runId-secret"
    $createdNetworks.Add($network)
    $createdContainers.Add($pgContainer)
    $createdContainers.Add($apiContainer1)
    $createdContainers.Add($apiContainer2)
    $createdVolumes.Add($pgVolume)
    & docker network create $network | Out-Null
    Assert-DockerSuccess "network create"
    & docker volume create $pgVolume | Out-Null
    Assert-DockerSuccess "pg volume create"
    & docker run -d --name $pgContainer --network $network `
        -e POSTGRES_USER=qrrender -e POSTGRES_PASSWORD=$pgPassword -e POSTGRES_DB=qrrender `
        -v "${pgVolume}:/var/lib/postgresql" postgres:18-trixie | Out-Null
    Assert-DockerSuccess "run postgres"
    $createdContainers.Add($pgContainer)

    $pgReady = $false
    for ($attempt = 0; $attempt -lt 60; $attempt++) {
        & docker exec $pgContainer pg_isready -U qrrender -d qrrender *> $null
        if ($LASTEXITCODE -eq 0) {
            $pgReady = $true
            break
        }
        Start-Sleep -Seconds 1
    }
    if (-not $pgReady) {
        throw "PostgreSQL container did not become ready."
    }

    $connectionString = "Host=$pgContainer;Port=5432;Database=qrrender;Username=qrrender;Password=$pgPassword"
    $port = Get-FreePort
    & docker run -d --name $apiContainer1 --network $network -p "127.0.0.1:$($port):8080" `
        -e Storage__Provider=PostgreSql -e "ConnectionStrings__QrRender=$connectionString" $ImageTag | Out-Null
    Assert-DockerSuccess "run postgres api 1"
    $baseUrl = "http://127.0.0.1:$port"
    Wait-Api $baseUrl
    Assert-SmokeCatalog $baseUrl
    & docker rm -fv $apiContainer1 | Out-Null
    Assert-DockerSuccess "remove postgres api 1"
    $port = Get-FreePort
    & docker run -d --name $apiContainer2 --network $network -p "127.0.0.1:$($port):8080" `
        -e Storage__Provider=PostgreSql -e "ConnectionStrings__QrRender=$connectionString" $ImageTag | Out-Null
    Assert-DockerSuccess "run postgres api 2"
    $baseUrl = "http://127.0.0.1:$port"
    Wait-Api $baseUrl
    Assert-PersistedCatalog $baseUrl
    & docker rm -fv $apiContainer2 | Out-Null
    Assert-DockerSuccess "remove postgres api 2"
    Write-Host "PostgreSQL container smoke test passed."
}
finally {
    foreach ($container in $createdContainers) {
        & docker rm -fv $container *> $null
    }
    foreach ($network in $createdNetworks) {
        & docker network rm $network *> $null
    }
    foreach ($volume in $createdVolumes) {
        & docker volume rm $volume *> $null
    }
}
