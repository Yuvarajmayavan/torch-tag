# Room Wars live content

Changes here reach phones **without a new APK**. Push to `native-unity`; the workflow
`rw-content.yml` publishes them to the GitHub release `content` (a pre-release, so the
APK update check ignores it). The app checks it a few seconds after it opens.

`live.json`:

| field | what it does | when it shows |
|---|---|---|
| `minApp` | lowest APK build number that may use this pack | — |
| `message` | gold line on the home screen | at once |
| `balance` | `playerHp`, `robotHp` / `robotDamage` (multipliers), `coopWaves`, `drinkEvery` (s), `boostTime` (s), `boostRate`, `guns`: `[{"id":"rifle","damage":22,"rate":0.1,"reload":2,"mag":30}]` (0 = unchanged) | at once (new matches) |
| `skins` | extra gun skins: `name`, `mode` 0–7 (0 plain, 1 camo, 2 metal, 3 neon, 4 carbon, 5 digital, 6 plasma, 7 spectre), `level`, colours `c1` `c2` `c3` `paint` | next app start |
| `poster` | file name in `files/` (JPG, about 2048×930) for the home background | next app start |
| `guns` | `[{"replace":"rifle","name":"AK-74M","type":"ASSAULT RIFLE","model":"ak74.glb","credit":"AK-74M by FJH (CC-BY)","rot":"auto","length":0,"flip":false}]` — a `.glb` in `files/` takes the look of a built-in gun (stats stay) | next app start |

Every publish also packs the newest Gun Studio (`gun-studio` repository, main branch), so new guns and parts there reach the
app without an APK: run the workflow "Publish live content (Room Wars)" after changing Gun Studio.

Built-in gun ids: pistol, magnum, smg, spectre, rifle, burst, dmr, lmg, shotgun, riot.
Keep skins in the same order once published: a player's saved skin is stored by position.
