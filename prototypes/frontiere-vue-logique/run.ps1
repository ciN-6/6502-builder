# PROTOTYPE, jetable. Importe (traductions CSV), compile et lance la scène.
# Arguments optionnels après -- : --locale=fr --speed=1000000 --instant --short --collide --stats --shot=<png> --after=<s>
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$game = Join-Path $PSScriptRoot 'game'
$godot = Join-Path $root 'tools\godot.ps1'
if (-not (Test-Path (Join-Path $game 'i18n\messages.fr.translation'))) { & $godot --headless --path $game --import }
& $godot --headless --path $game --build-solutions --quit
& $godot --path $game @args
