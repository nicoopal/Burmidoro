# Descarga las grabaciones de campanas y canto gregoriano desde Wikimedia Commons
# (licencias libres: dominio publico, CC0, CC BY, CC BY-SA) y escribe CREDITS.md.
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File tools\fetch-sounds.ps1 [-Reintentos 10]
#   -PausaSeg  segundos entre descargas (Wikimedia limita los pedidos seguidos)
#   -Estricto  termina con error si falta alguna grabación (lo usa el build de releases)
param([int]$Reintentos = 10, [int]$EsperaMin = 3, [int]$PausaSeg = 4, [switch]$Estricto)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$snd = Join-Path $root 'src\Burmidoro\Assets\Sounds'
$ch = Join-Path $root 'src\Burmidoro\Assets\Chant'
New-Item -ItemType Directory -Force $snd, $ch | Out-Null
$h = @{ 'User-Agent' = 'BurmidoroAssetFetcher/0.1 (one-time download of a few CC-licensed sounds for an open-source desktop app)' }

$items = @(
    @{ K = 'angelus_havre'; T = "File:Sonnerie de l'angélus de la cathédrale Notre-Dame du Havre.wav"; D = $snd }
    @{ K = 'carillon_westminster'; T = 'File:Carillon Saint-Roch-Quebec City, Canada.wav'; D = $snd }
    @{ K = 'campana_difuntos'; T = 'File:Totenglocke aus der Friedhofskapelle am Friedhof 2016.ogg'; D = $snd }
    @{ K = 'campana_glocke'; T = 'File:Glocke.ogg'; D = $snd }
    @{ K = 'repique_distesa'; T = 'File:Esempio del suono distesa delle campane.ogg'; D = $snd }
    @{ K = 'repique_slancio'; T = 'File:Esempio del suono a slancio.ogg'; D = $snd }
    @{ K = 'campanilla'; T = 'File:Striking a bell 15cm large.ogg'; D = $snd }
    @{ K = 'salve_regina_campanas'; T = 'File:Salve Regina.ogg'; D = $snd }
    @{ K = 'campana_szeged'; T = 'File:Szent Gellért-harang (Szeged).ogg'; D = $snd }
    @{ K = '01_puer_natus_est'; T = 'File:Puer.natus.est.ogg'; D = $ch }
    @{ K = '02_rorate'; T = 'File:Rorate.ogg'; D = $ch }
    @{ K = '03_schola_ave_maria'; T = 'File:Schola Gregoriana-Ave Maria.ogg'; D = $ch }
    @{ K = '04_schola_kyrie'; T = 'File:Schola Gregoriana-Kyrie eleison.ogg'; D = $ch }
    @{ K = '05_veni_sancte_spiritus'; T = 'File:Veni.sancte.spiritus.ogg'; D = $ch }
    @{ K = '06_schola_deus_in_adjutorium'; T = 'File:Schola Gregoriana-Deus in adjutorium meum intende.ogg'; D = $ch }
    @{ K = '07_ecce_lignum_crucis'; T = 'File:Ecce.lignum.Crucis.ogg'; D = $ch }
    @{ K = '08_schola_tantum_ergo'; T = 'File:Tantum Ergo I Gregorian.ogg'; D = $ch }
    @{ K = '09_ostersequenz'; T = 'File:Ostersequenz.ogg'; D = $ch }
    @{ K = '10_schola_magnificat'; T = 'File:Schola Gregoriana-Antiphona et Magnificat.ogg'; D = $ch }
    @{ K = '11_lamentation'; T = 'File:Lamentation.III.Karsamstag.ogg'; D = $ch }
)

$credits = @()
$faltan = @()
foreach ($it in $items) {
    $u = "https://commons.wikimedia.org/w/api.php?action=query&format=json&prop=imageinfo|videoinfo&iiprop=url|extmetadata&iiextmetadatafilter=LicenseShortName|Artist&viprop=derivatives&titles=" + [uri]::EscapeDataString($it.T)
    $p = (Invoke-RestMethod $u -Headers $h).query.pages.PSObject.Properties.Value | Select-Object -First 1
    $ii = $p.imageinfo[0]
    $url = $ii.url -replace '\?.*$', ''
    if ($url -like '*.wav') {
        $d = $p.videoinfo[0].derivatives | Where-Object { $_.src -like '*.mp3*' } | Select-Object -First 1
        $url = $d.src -replace '\?.*$', ''; $ext = '.mp3'
    } else { $ext = [IO.Path]::GetExtension($url) }
    $out = Join-Path $it.D ($it.K + $ext)
    if (-not (Test-Path $out) -or (Get-Item $out).Length -lt 1000) {
        $ok = $false
        for ($r = 0; $r -lt $Reintentos -and -not $ok; $r++) {
            try { Invoke-WebRequest $url -OutFile $out -Headers $h -UseBasicParsing; $ok = $true }
            catch {
                if (Test-Path $out) { Remove-Item $out -Force }
                Write-Host "  $($it.K): $($_.Exception.Message) - reintento en $EsperaMin min"
                Start-Sleep -Seconds ($EsperaMin * 60)
            }
        }
        if (-not $ok) { Write-Host "NO se pudo bajar $($it.K)"; $faltan += $it.K; continue }
        Write-Host "OK $($it.K)$ext"
        Start-Sleep -Seconds $PausaSeg
    }
    $credits += [pscustomobject]@{
        File = $it.K + $ext; Title = $it.T.Substring(5); License = $ii.extmetadata.LicenseShortName.value
        Artist = (($ii.extmetadata.Artist.value -replace '<[^>]+>', '') -replace '\s+', ' ').Trim()
        Page = 'https://commons.wikimedia.org/wiki/' + [uri]::EscapeDataString(($it.T -replace ' ', '_')).Replace('%3A', ':')
    }
}

$md = @('# Créditos', '', 'Burmidoro usa grabaciones de **Wikimedia Commons** con licencias libres. Gracias a sus autores.', '',
    '| Archivo | Obra | Autor | Licencia |', '|---|---|---|---|')
foreach ($c in $credits) { $md += "| ``$($c.File)`` | [$($c.Title)]($($c.Page)) | $($c.Artist) | $($c.License) |" }
$md += ''
$md += 'Las grabaciones se recortan y normalizan al reproducirse; los archivos originales no se modifican.'
$md += 'Las obras CC BY-SA se redistribuyen bajo la misma licencia.'
$md += ''
$md += '## Tipografías'
$md += ''
$md += '- **Cinzel** y **Cinzel Decorative** (Natanael Gama) — SIL Open Font License 1.1'
$md += '- **Cormorant Garamond** (Christian Thalmann, Catharsis Fonts) — SIL Open Font License 1.1'
$md += '- **UnifrakturMaguntia** (J. "Mach" Wust) — SIL Open Font License 1.1'
$md += ''
$md += 'Los textos de las licencias están en `src/Burmidoro/Fonts/`.'
$md += ''
$md += 'Los sonidos de campana sintetizados (campana mayor, carillón, repique, Ángelus sintetizado, etc.) los genera la propia app.'
[IO.File]::WriteAllText((Join-Path $root 'CREDITS.md'), ($md -join "`r`n"), (New-Object Text.UTF8Encoding $false))
Write-Host "Listo: $($credits.Count) archivos, CREDITS.md escrito."
if ($faltan) {
    Write-Host "Faltan $($faltan.Count): $($faltan -join ', ')"
    if ($Estricto) { exit 1 }
}
