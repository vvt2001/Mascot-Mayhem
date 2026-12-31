# Mascot Mayhem: tài liệu kỹ thuật và số liệu

Phần giới thiệu game nằm ở [README.md](../README.md). Ba faction: **Advent**, **Justice** và **Promise**, luật và số liệu theo Brood War. Mọi đường dẫn bên dưới tính từ thư mục gốc của dự án. `ref images` và `Tools` chỉ có trên máy làm game, không có trên GitHub.

## Cấu trúc

- `src/Game.Sim`: toàn bộ luật chơi, C# thuần, không dùng Godot và không dùng số thực. Cùng seed và cùng lệnh thì mọi máy ra cùng kết quả, để sau này làm multiplayer lockstep.
- `src/Game.Tests`: test luật chơi.
- `src/Game.Bench`: đo tốc độ và cân bằng.
- `godot`: hình ảnh, điều khiển, giao diện. Mở `godot/project.godot` bằng Godot 4.8 .NET.
- `godot/data/game.json`: số liệu quân, nhà, kỹ năng (`abilities`) và nâng cấp (`upgrades`), lấy theo Brood War. `Milli` = phần nghìn, 24 `Ticks` = 1 giây (một khung hình Brood War ở tốc độ Fastest), 1 ô = 1 ô của Brood War, `supplyHalves` = nửa supply. Riêng tầm nhìn: `sight` là số của Brood War, `extraSight` ở đầu file (đang là 2) được cộng thêm cho mọi quân và nhà, vì camera thấy rộng hơn Brood War.
- `godot/art/units`: hình unit dạng pixel, 8 hướng, có khung đứng, đi (hoặc bay), ngắm và đánh, kèm hình nhỏ cho khung lệnh (`_icon`, `_small`). Các file này do `art-src/unit-models` tạo ra, đừng sửa tay.
- `godot/art/buildings`: hình nhà và tài nguyên, cũng do `art-src/unit-models` tạo ra: các khung lặp, rồi 3 khung đang xây.
- `art-src/unit-models`: model 3D. Lính ở `Mascots.cs` (theo ảnh mẫu), `MascotVariants.cs` (biến thể), `PromiseMascots.cs` và `PromiseMascots2.cs` (phe Promise), nhà ở `Buildings.cs`, `TechBuildings.cs` và `PromiseBuildings.cs`. Sửa rồi chạy lệnh bên dưới. `Render.cs` là phần chuyển 3D thành pixel.
- `godot/art/env`: pixel art môi trường, do `python art-src/make_environment_art.py` vẽ ra. Sửa màu hoặc hình trong file đó rồi chạy lại.
- `godot/art/ui`: chữ pixel, khung nút và bảng, do `python art-src/ui/make_ui.py` vẽ ra. Tiêu đề game (`logo.png`) và logo từng phe (`logo_advent.png`...) do `art-src/logos` vẽ: tiêu đề ở `Title.cs`, logo phe ở `Factions.cs`, vẽ lại theo ảnh trong `ref images/faction title logo`.
- `godot/art/hud`: icon lệnh, kỹ năng và hai cột trang trí của khung lệnh, vẽ từ model trong `art-src/unit-models/HudArt.cs` (id `hud`). Khung, ô lệnh của từng phe nằm trong `godot/art/ui`, do `make_ui.py` vẽ.
- `godot/art/fx`: đạn và vệt đánh của từng mascot, do `python art-src/fx/make_shots.py` vẽ ra. Mỗi hình là một lưới chữ cái trong file đó. Quân nào bắn hình gì: xem `ShootEffect` trong `WorldView.cs`.
- `godot/art/sfx`: hiệu ứng âm thanh, do `python art-src/sfx/make_sfx.py` tổng hợp ra (không dùng mẫu có sẵn). Mỗi tiếng là một hàm ngắn trong file đó.
- `godot/scripts/Sound.cs`: quyết định lúc nào phát tiếng nào.
- `godot/scripts/Console.cs`: khung lệnh dưới màn hình: bản đồ nhỏ, hình quân đang chọn, 9 ô lệnh. `PlayerControl.cs` quyết định ô nào có lệnh gì.
- `src/Game.Sim/Sim.Promise.cs`: những thứ chỉ Promise có: khiên, trường năng lượng của Hope Crystal, hai quân nhập làm một, bánh và cún do quân tự làm ra, và các kỹ năng của phe.
- `src/Game.Sim/Match.cs`, `MatchFile.cs`, `Snapshot.cs`: một trận đấu cùng bản ghi lệnh, file save và replay, và cách đóng gói toàn bộ trạng thái trận. `godot/scripts/Archive.cs`, `ArchivePage.cs`, `ReplayBar.cs`: cất file, trang danh sách, thanh tua replay.
- `godot/scripts/Menu.cs`, `Ui.cs`, `Backdrop.cs`: menu chính, các khối giao diện pixel và trận đánh chạy sau menu.
- `src/Game.Sim/MapData.cs`: layout các map (`CreateLadder` là Duet, `CreateQuartet`, `CreateGrandLive`): các tầng đất, dốc, mỏ, hồ, cụm cây. Chỉ vẽ một góc, phần còn lại tự đối xứng.
- `godot/scripts/Terrain.cs`: dựng map thành địa hình 3D và rải cây cỏ. Chỉ để nhìn, không ảnh hưởng luật chơi.

## Lệnh hay dùng

```
dotnet test src/Game.Tests -c Release
dotnet run -c Release --project src/Game.Bench -- perf
dotnet run -c Release --project src/Game.Bench -- duel
dotnet run -c Release --project src/Game.Bench -- ai 60
dotnet run -c Release --project src/Game.Bench -- watch 1 # kể lại một trận AI đấu AI, thứ tự xây nhà và quân mỗi phút
dotnet run -c Release --project src/Game.Bench -- save    # thời gian và dung lượng khi lưu một trận
dotnet run -c Release --project src/Game.Bench -- levels  # mỗi mức AI đấu với mức ngay dưới, hai bên cùng phe
dotnet run -c Release --project src/Game.Bench -- map quartet              # in layout map ra chữ (duet, quartet, grandlive, encore)
dotnet run -c Release --project src/Game.Bench -- melee grandlive teams 2 200   # AI đấu AI nhiều người: teams hoặc alone, số trận, số giây tính toán tối đa mỗi trận
```

Vẽ lại hình lính, nhà và tài nguyên từ model 3D (vài phút), rồi mở Godot để nó import lại. Thêm `--sheet=xem-thu.png` nếu muốn một ảnh tổng hợp để xem:

```
dotnet run -c Release --project art-src/unit-models -- godot/art
```

Thêm id ở cuối (ví dụ `-- xem-thu grem_mech --sheet=xem-thu.png`) để chỉ vẽ vài hình ra thư mục khác.

Vẽ lại tiêu đề và logo phe (đổi ảnh mẫu thì chạy lệnh đầu trước):

```
godot_console --headless --script art-src/logos/to_png.gd -- "ref images/faction title logo" thu-muc-tam
dotnet run -c Release --project art-src/logos -- thu-muc-tam godot/art godot/art/ui
```

Trong thư mục `godot`, sau `dotnet build` (`godot_console` là Godot 4.8 .NET bản console):

```
godot_console --headless --path . -- --selftest     # tự chơi thử bằng chuột và phím giả lập
godot_console --headless --path . -- --selftest --faction=2   # như trên, cho những thứ chỉ Promise có
godot_console --path . -- --stress                  # đo FPS với 800 unit
godot_console --path . -- --stress --map=grandlive --ticks=14000   # đo FPS giữa một trận 8 máy đấu nhau
godot_console --path . -- --shot=xem.png --map=quartet --players=4 --teams --play --ticks=3000   # chụp một trận trên map khác
godot_console --path . -- --shot=xem.png --faction=2 --versus=0 --ticks=9000 --fight=26   # chụp lúc hai phe đang đánh nhau, từ 26 quân trở lên
godot_console --path . --fixed-fps 30 -- --shot=xem.png --ticks=10 --parade=shots --film=28 --zoom=1 --focus=62,58   # chụp từng khung lúc mọi quân đang bắn
```

## Lưu trận và replay

- **Tự lưu**: mỗi 3 phút, và khi bỏ dở trận để về menu, mở trận khác hoặc tắt game. Giữ 3 bản mới nhất.
- **Tự tay lưu**: `F5` lưu nhanh (một ô, lần sau ghi đè lần trước), hoặc `Esc` > SAVE GAME để đặt tên.
- **Mở lại**: LOAD ở menu chính, hoặc `Esc` > LOAD GAME. Trận tiếp tục đúng chỗ đã lưu, còn nguyên nhóm quân, camera và những gì đã thăm dò.
- **Replay**: trận nào dài từ 20 giây đều được ghi lại, kể cả trận AI đấu AI, giữ 50 trận gần nhất. Xem ở REPLAYS trong menu chính, hoặc WATCH REPLAY khi trận vừa xong.
- Khi xem replay: bấm vào thanh thời gian để nhảy tới lúc bất kỳ, tốc độ 1X đến 8X, `Space` để dừng hoặc chạy tiếp. Thấy toàn bản đồ và tài nguyên của mọi người.
- File nằm trong `%APPDATA%\Godot\app_userdata\Mascot Mayhem`, thư mục `saves` và `replays` (nút OPEN FOLDER mở tới đó).
- Save và replay chỉ dùng được với đúng bản game đã tạo ra chúng. Đổi `game.json` hoặc bất kỳ file nào trong `src/Game.Sim` thì các file cũ vẫn hiện trong danh sách nhưng không mở được.

## Map

Chọn ở trang đầu của menu PLAY (và WATCH AI VS AI).

| Map | Người chơi | Cỡ (ô) | Số mỏ | Đặc điểm |
|---|---|---|---|---|
| Duet | 2 | 128x128 | 10 | Map đấu hạng 1v1, ba đường tấn công |
| Quartet | 4 | 192x192 | 20 | Mỗi góc một người, đồi ở giữa có dốc cả bốn phía |
| Grand Live | 8 | 256x256 | 28 | Theo ý tưởng The Hunters: 4 góc và 4 cạnh, giữa hai người hàng xóm luôn có một mỏ để tranh |
| Encore | 8 | 256x256 | 28 | Như Grand Live, mỗi cụm Penlight và mỗi suối có 50.000 (theo ý tưởng Big Game Hunters) |

Map nào cũng có 3 tầng đất: main ở tầng cao nhất, natural ở tầng giữa, trung tâm ở tầng thấp. Chỉ lên xuống bằng dốc, và đứng dưới thấp không thấy được trên cao.

Trên map nhiều người chọn được 2, 4, 6 hoặc đủ người, và một trong hai luật:

- **Free for all**: ai cũng là địch của nhau.
- **Two teams**: chia đôi. Đồng minh ngồi cạnh nhau, thấy chung tầm nhìn, hồi máu và giúp nhau khi bị đánh, không đánh trúng nhau. Thắng thua tính theo cả đội.

Vị trí xuất phát ngẫu nhiên mỗi trận. Bạn luôn là màu xanh dương; mỗi người còn lại một màu riêng, hiện ở góc trên bên phải. Ai mất hết nhà thì bị loại và quân còn lại biến mất. Nếu bạn bị loại trước, bấm WATCH THE REST để xem tiếp.

## Đối thủ máy

Chọn phe đối thủ (Advent, Justice, Promise hoặc ngẫu nhiên) và độ khó sau khi chọn map. Khi có hai người cùng phe, quân và nhà có viền theo màu của chủ.

- **Easy**: ít thợ, quân tối đa 18 supply, đánh lần đầu sau phút thứ 8, không dùng kỹ năng.
- **Normal**: phản ứng chậm hơn Hard, quân tối đa 45 supply, đánh lần đầu sau phút thứ 7.
- **Hard**: chơi hết sức, không ăn gian tài nguyên.
- **Insane**: như Hard, mỗi chuyến khai thác được thêm 50%.

Các con số này nằm ở đầu `src/Game.Sim/SimpleAi.cs`. Mọi mức đều biết sẵn vị trí nhà của đối phương.

## Tài nguyên

- **Penlight** (như minerals): 8 cụm mỗi mỏ.
- **Kirameki** (như Vespene gas): mỗi mỏ một Kirameki Spring. Phải xây Kirameki Well (Advent), Kirameki Pump (Justice) hoặc Stardust Siphon (Promise) lên trên, 3 thợ là đủ một suối. Suối cạn thì mỗi chuyến còn lấy được 2.

## Thứ tự mở khóa nhà

Giống Brood War. Trong ngoặc là công trình tương ứng.

**Gloom (creep):** nhà Advent phải đặt trên Gloom, trừ The Cell và Kirameki Well. The Cell (và các bản nâng cấp), Crystal Sprout, Abyss Tentacle và Eye Tower lan Gloom ra 10 ô mỗi bên và khoảng 6 ô trên dưới, mỗi nguồn 1 ô sau 16 tick. Mất nguồn thì Gloom rút dần, chỉ còn lại dưới chân nhà. Justice và Promise không xây được trên Gloom. Luật ở `src/Game.Sim/Sim.Creep.cs`.

**Advent** (Zerg). Mọi quân nở từ ấu trùng ở The Cell.

| Nhà | Cần có | Mở khóa |
|---|---|---|
| The Cell (Hatchery) | | Novelite, Novelite Balloon |
| Kirameki Well (Extractor) | | Kirameki |
| Abyss Cave (Spawning Pool) | The Cell | Ruffian, Grand Prison, Gem Mine, Abyss Tentacle |
| Forbidden Library (Evolution Chamber) | The Cell | Eye Tower |
| Crystal Sprout (Creep Colony) | The Cell | lan Gloom; nâng thành Abyss Tentacle (Sunken) hoặc Eye Tower (Spore) |
| Gem Mine (Hydralisk Den) | Abyss Cave | Pebble; Spiked Pebble khi có Grand Prison |
| Grand Prison (Lair), nâng từ The Cell | Abyss Cave | Birdcage Tower, Page Nest |
| Birdcage Tower (Spire) | Grand Prison | Jailbird, Jailbird Chick |
| Page Nest (Queen's Nest) | Grand Prison | Page, Abyssal Prison |
| Abyssal Prison (Hive), nâng từ Grand Prison | Page Nest | Novelknight Hall, Ink Pond, Grand Birdcage |
| Grand Birdcage (Greater Spire) | Abyssal Prison | Jailbird Warden, Jailbird Storm |
| Novelknight Hall (Ultralisk Cavern) | Abyssal Prison | Novelknight |
| Ink Pond (Defiler Mound) | Abyssal Prison | Bookwyrm |

**Justice** (Terran).

| Nhà | Cần có | Mở khóa |
|---|---|---|
| Hall of Justice (Command Center) | | Otomo Worker |
| Rose Garden (Supply Depot), Kirameki Pump (Refinery) | | supply, Kirameki |
| Training Ground (Barracks) | Hall of Justice | Otomo Rifleman |
| Design Office (Engineering Bay) | Hall of Justice | Firework Tower (Missile Turret) |
| Otomo Academy (Academy) | Training Ground | Otomo Flamer, Otomo Medic |
| Rose Bunker (Bunker) | Training Ground | chứa 4 lính |
| Gremlin Workshop (Factory) | Training Ground | Grem; gắn Machine Annex (Machine Shop) để có Rosarian |
| Armory (Armory) | Gremlin Workshop | Grem Mech, Chattini Valkyrie |
| Chattini Airfield (Starport) | Gremlin Workshop | Chattini Pilot; gắn Control Tower (Control Tower) để có các tàu khác |
| Research Institute (Science Facility) | Chattini Airfield | Chattini Scientist; gắn Physics Lab (Physics Lab) hoặc Covert Office (Covert Ops) |
| Physics Lab | Research Institute | Chattini Battleship |
| Covert Office | Research Institute | Otomo Phantom (cần thêm Otomo Academy) |

Hall of Justice gắn được một trong hai phần: Searchlight Tower (Comsat Station, cần Otomo Academy) hoặc Verdict Silo (Nuclear Silo, cần Covert Office).

**Promise** (Protoss). Sapling chỉ đặt nhà rồi quay về đào tiếp, nhà tự hiện ra. Mọi nhà trừ World Tree, Hope Crystal và Stardust Siphon phải nằm trong trường năng lượng của một Hope Crystal; mất crystal thì nhà ngừng hoạt động.

| Nhà | Cần có | Mở khóa |
|---|---|---|
| World Tree (Nexus) | | Sapling |
| Hope Crystal (Pylon), Stardust Siphon (Assimilator) | | supply và trường năng lượng, Kirameki |
| Hour Gate (Gateway) | World Tree | Brat |
| Chaos Forge (Forge) | World Tree | Sundial (Photon Cannon), nâng cấp vũ khí, giáp, khiên |
| Halo Fountain (Shield Battery) | Hour Gate | nạp lại khiên |
| Clockwork Core (Cybernetics Core) | Hour Gate | Kronie |
| Chaos Gym (Citadel of Adun) | Clockwork Core | Brat chạy nhanh |
| Twilight Chapel (Templar Archives) | Chaos Gym | IRyStocrat, Hooman |
| Star Bakery (Robotics Facility) | Clockwork Core | Sapling Lift |
| Star Mill (Robotics Support Bay) | Star Bakery | Sanallite |
| Owl Observatory (Observatory) | Star Bakery | Hooman Lookout |
| Comet Hangar (Stargate) | Clockwork Core | Brat Pilot, Brat Dicer |
| Orrery (Fleet Beacon) | Comet Hangar | Big Sanallite |
| Grand Clocktower (Arbiter Tribunal) | Comet Hangar, Twilight Chapel | Kronie Timekeeper |

Cố ý bỏ, cả ba cùng lúc để hai phe bù cho nhau: Nydus Canal, nhà Justice bay lên và nhà Justice tự cháy khi máu thấp.

## Unit

Dòng in nghiêng là biến thể thêm vào, các dòng khác theo `ref images/troop ref.xlsx`. Trong ngoặc là quân Brood War được lấy làm mẫu.

| Advent | Justice | Promise |
|---|---|---|
| Novelite (Drone) | Otomo Worker (SCV) | Sapling (Probe) |
| *Novelite Balloon* (Overlord), cho supply | Otomo Rifleman (Marine) | Brat (Zealot), cắn hai phát mỗi lần |
| Ruffian (Zergling), ra 2 con | Otomo Flamer (Firebat) | Kronie (Dragoon) |
| Pebble (Hydralisk) | *Otomo Medic* (Medic), lên dây cót để hồi máu cho mascot trên mặt đất | IRyStocrat (High Templar) |
| *Spiked Pebble* (Lurker), tiến hóa từ Pebble, đánh xuyên hàng | Otomo Phantom (Ghost) | Hooman (Dark Templar), luôn tàng hình |
| Jailbird (Mutalisk) | Grem (Vulture) | *Seraph IRyStocrat* (Archon), hai IRyStocrat nhập lại |
| *Jailbird Chick* (Scourge), lao vào quân bay và nổ | Rosarian (Siege Tank) | *Nightmare Hooman* (Dark Archon), hai Hooman nhập lại |
| *Jailbird Warden* (Guardian), tiến hóa từ Jailbird, đánh đất tầm xa | *Grem Mech* (Goliath) | *Sapling Lift* (Shuttle), chở 8 chỗ |
| *Jailbird Storm* (Devourer), tiến hóa từ Jailbird, đánh trời | Chattini Pilot (Wraith) | Sanallite (Reaver), nướng Fresh Bun rồi thả chạy tới địch |
| Page (Queen) | *Chattini Transport* (Dropship), chở 8 chỗ | *Hooman Lookout* (Observer), tàng hình, thấy quân ẩn |
| Novelknight (Ultralisk) | *Chattini Valkyrie* (Valkyrie), tên lửa đánh trời | *Brat Pilot* (Scout) |
| *Bookwyrm* (Defiler) | Chattini Scientist (Science Vessel) | *Brat Dicer* (Corsair) |
| | *Chattini Battleship* (Battlecruiser) | *Big Sanallite* (Carrier), nuôi Sanallite Pup bay ra đánh |
| | | *Kronie Timekeeper* (Arbiter), giấu mọi quân ở gần |

Quân bay đi thẳng qua vách đá, rừng và nhà, nhìn được lên cao.

## Luật đánh

Theo Brood War: có đòn thường, đòn trị quân to (Explosive: 50% với quân nhỏ, 75% với quân vừa) và đòn trị quân nhỏ (Concussive: 50% với quân vừa, 25% với quân to). Trong game không hiện hai tên này mà ghi thẳng tác dụng. "Organic" và "Mechanical" hiện là Mascot và Machine, "Detector" là Lookout, "Larva" là Hatchling. Trong `game.json` và code vẫn giữ tên gốc cho dễ đối chiếu; sát thương lan giảm dần theo khoảng cách; bắn từ dưới lên cao chỉ trúng khoảng một nửa. Quân và nhà của Advent tự hồi máu. Quân và nhà của Promise có thêm khiên: khiên chịu đòn trước, không tính giáp hay cỡ quân, rồi tự đầy lại. Quân tàng hình, chui đất và mìn chỉ bị đánh khi có quân hoặc nhà phát hiện ở gần: Novelite Balloon, Eye Tower, Firework Tower, Chattini Scientist, Searchlight, Hooman Lookout, Sundial.

## Kỹ năng

Trong ngoặc là kỹ năng Brood War tương ứng. Năng lượng, tầm, thời gian và giá nằm trong `game.json`.

| Kỹ năng | Quân hoặc nhà | Phím | Năng lượng | Nghiên cứu ở |
|---|---|---|---|---|
| Burrow (Burrow) | Novelite, Ruffian, Pebble, Bookwyrm, Corrupted Otomo | `U` |  | The Cell |
| Burrow (Burrow của Lurker) | Spiked Pebble | `U` |  | có sẵn |
| Bookmark (Parasite) | Page | `R` | 75 | có sẵn |
| Living Pages (Spawn Broodlings) | Page | `T` | 150 | Page Nest |
| Sticky Ink (Ensnare) | Page | `E` | 75 | Page Nest |
| Corrupt (Infest Command Center) | Page | `I` |  | có sẵn |
| Ink Cloud (Dark Swarm) | Bookwyrm | `W` | 100 | có sẵn |
| Cursed Ink (Plague) | Bookwyrm | `G` | 150 | Ink Pond |
| Devour (Consume) | Bookwyrm | `C` |  | Ink Pond |
| Repair (Repair) | Otomo Worker | `R` |  | có sẵn |
| Energy Drink (Stim Pack) | Otomo Rifleman, Otomo Flamer | `T` |  | Otomo Academy |
| Tune-Up (Restoration) | Otomo Medic | `R` | 50 | Otomo Academy |
| Flash Photo (Optical Flare) | Otomo Medic | `F` | 75 | Otomo Academy |
| Cloak (Personnel Cloaking) | Otomo Phantom | `C` | 25 | Covert Office |
| Handcuffs (Lockdown) | Otomo Phantom | `L` | 100 | Covert Office |
| Final Verdict (Nuclear Strike) | Otomo Phantom | `N` |  | có sẵn |
| Lay Mine (Spider Mines) | Grem | `I` |  | Machine Annex |
| Artillery Mode (Siege Mode) | Rosarian | `O` |  | Machine Annex |
| Walk Mode (Tank Mode) | Rosarian (Artillery) | `O` |  | có sẵn |
| Cloak (Cloaking Field) | Chattini Pilot | `C` | 25 | Control Tower |
| Barrier (Defensive Matrix) | Chattini Scientist | `D` | 100 | có sẵn |
| Power Cut (EMP Shockwave) | Chattini Scientist | `E` | 100 | Research Institute |
| Toxic Beam (Irradiate) | Chattini Scientist | `I` | 75 | Research Institute |
| Giga Cannon (Yamato Gun) | Chattini Battleship | `Y` | 150 | Physics Lab |
| Searchlight (Scanner Sweep) | Searchlight Tower | `E` | 50 | có sẵn |
| Storm of Hope (Psionic Storm) | IRyStocrat | `T` | 75 | Twilight Chapel |
| Mirror Image (Hallucination) | IRyStocrat | `L` | 100 | Twilight Chapel |
| Ascend (Archon Warp) | hai IRyStocrat | `R` |  | có sẵn |
| Nightmare (Dark Archon Meld) | hai Hooman | `R` |  | có sẵn |
| Backfire (Feedback) | Nightmare Hooman | `F` | 50 | có sẵn |
| Hypnotic Stare (Mind Control) | Nightmare Hooman | `C` | 150 | Twilight Chapel |
| Bad Dream (Maelstrom) | Nightmare Hooman | `E` | 100 | Twilight Chapel |
| Bad Roll (Disruption Web) | Brat Dicer | `D` | 125 | Orrery |
| Rewind (Recall) | Kronie Timekeeper | `R` | 150 | Grand Clocktower |
| Time Stop (Stasis Field) | Kronie Timekeeper | `T` | 100 | Grand Clocktower |
| Refill (Recharge Shields) | Halo Fountain | `R` | 1 cho mỗi 2 khiên | có sẵn |

Mỗi Verdict Silo phải nạp một Final Verdict trước, rồi Otomo Phantom mới gọi được.

## Nâng cấp

`x3` là có 3 bậc. Mỗi nhà nghiên cứu một thứ một lúc, bấm `Esc` để hủy và lấy lại tiền.

**Advent**

| Nhà | Nâng cấp |
|---|---|
| The Cell | Burrow (Burrowing) |
| Grand Prison | Balloon Eyes (Antennae), Hot Air (Pneumatized Carapace), Balloon Baskets (Ventral Sacs) |
| Abyss Cave | Swift Paws (Metabolic Boost), Frenzy (Adrenal Glands) |
| Forbidden Library | Claws and Blades x3, Gem Power x3, Thick Skin x3 |
| Gem Mine | Rolling Stones (Muscular Augments), Sharp Shards (Grooved Spines), Spike Growth (Lurker Aspect) |
| Birdcage Tower | Sharp Feathers x3, Thick Feathers x3 |
| Page Nest | Living Pages (Spawn Broodlings), Sticky Ink (Ensnare), Deep Reading (Gamete Meiosis) |
| Novelknight Hall | Charge Training (Anabolic Synthesis), Heavy Plate (Chitinous Plating) |
| Ink Pond | Cursed Ink (Plague), Devour (Consume), Bottomless Ink (Metasynaptic Node) |

**Justice**

| Nhà | Nâng cấp |
|---|---|
| Design Office | Otomo Gear x3, Otomo Uniforms x3 |
| Otomo Academy | Long Barrels (U-238 Shells), Energy Drinks (Stim Pack), Tune-Up (Restoration), Flash Photo (Optical Flare), Bigger Mainspring (Caduceus Reactor) |
| Machine Annex | Turbo Engine (Ion Thrusters), Gremlin Mines (Spider Mines), Artillery Mode (Siege Tech), Long-Range Rockets (Charon Boosters) |
| Armory | Workshop Firepower x3, Workshop Plating x3, Chattini Firepower x3, Chattini Plating x3 |
| Control Tower | Vanishing Act (Cloaking Field), Pilot Battery (Apollo Reactor) |
| Research Institute | Power Cut (EMP Shockwave), Toxic Beam (Irradiate), Scientist Battery (Titan Reactor) |
| Physics Lab | Giga Cannon (Yamato Gun), Battleship Battery (Colossus Reactor) |
| Covert Office | Handcuffs (Lockdown), Phantom Cloak (Personnel Cloaking), Night Goggles (Ocular Implants), Phantom Battery (Moebius Reactor) |

**Promise**

| Nhà | Nâng cấp |
|---|---|
| Chaos Forge | Council Power x3 (Ground Weapons), Council Armor x3 (Ground Armor), Halo Shields x3 (Plasma Shields) |
| Clockwork Core | Comet Guns x3 (Air Weapons), Comet Plating x3 (Air Armor), Long Hands (Singularity Charge) |
| Chaos Gym | Rat Race (Leg Enhancements) |
| Twilight Chapel | Storm of Hope (Psionic Storm), Mirror Image (Hallucination), High Notes (Khaydarin Amulet), Hypnotic Stare (Mind Control), Bad Dream (Maelstrom), Deep Sleep (Argus Talisman) |
| Star Mill | Hot Filling (Scarab Damage), Bigger Oven (Reaver Capacity), Tailwind (Gravitic Drive) |
| Owl Observatory | Swift Wings (Gravitic Boosters), Big Binoculars (Sensor Array) |
| Orrery | Radar Ears (Apial Sensors), Afterburner (Gravitic Thrusters), Full Basket (Carrier Capacity), Bad Roll (Disruption Web), Loaded Dice (Argus Jewel) |
| Grand Clocktower | Rewind (Recall), Time Stop (Stasis Field), Grand Mainspring (Khaydarin Core) |

## Âm thanh

Hiện chỉ có hiệu ứng, chưa có nhạc và giọng nói. Mascot kêu tiếng ngắn thay cho lời thoại.

- Đổi một tiếng: sửa hàm cùng tên trong `art-src/sfx/make_sfx.py` rồi chạy `python art-src/sfx/make_sfx.py ten_tieng`. Muốn dùng file thu thật thì chép đè file `.wav` cùng tên trong `godot/art/sfx`, và đừng chạy lại lệnh trên cho tiếng đó.
- Tiếng của quân nào: xem `Attack`, `Cast`, `VoiceOf` trong `Sound.cs`.
- Tiếng đánh nhau phát theo vị trí trên màn hình, ra ngoài màn hình thì nhỏ dần rồi tắt. Chỗ không nhìn thấy thì im lặng.
- Âm lượng chỉnh ở menu chính hoặc lúc tạm dừng, game tự nhớ.

## Phím

Khung lệnh có 9 ô như StarCraft, phím ghi ở góc ô. Rê chuột lên ô để xem giá và tác dụng.

- Lính: `M` đi, `S` dừng, `A` tấn công, `P` tuần tra, `H` giữ vị trí. Thợ: `G` khai thác, `R` sửa (Justice), `B` nhà cơ bản, `V` nhà nâng cao.
- Ô sản xuất, xây nhà và nghiên cứu dùng phím theo vị trí ô: `Q W E` / `A S D` / `Z X C`.
- Advent: chọn The Cell, bấm `Q` để chọn ấu trùng, rồi chọn quân.
- Kỹ năng: bấm phím ghi trên ô, rồi bấm trái vào mục tiêu hoặc bản đồ nhỏ.
- `Esc`: thôi chọn mục tiêu, lùi menu, hoặc hủy thứ đang làm và lấy lại tiền. Không có gì để hủy thì tạm dừng. `F10`: luôn tạm dừng.
- Chuột phải vào quân, nhà hoặc mỏ: vòng tròn nhấp nháy dưới chân mục tiêu (đỏ là địch, xanh là của mình, vàng là tài nguyên). Chuột phải vào quân của mình thì đi theo quân đó.
- Điểm tập kết (rally): chọn nhà sản xuất rồi chuột phải lên bản đồ, đường đứt quãng chỉ tới đó. Thợ mới ra **không tự khai thác**; chuột phải vào Penlight hoặc nhà lọc khi đang chọn nhà chính thì thợ mới sẽ tới đó làm luôn (đường vàng). The Cell giữ hai điểm riêng: mỏ cho thợ, mặt đất cho lính. Chuột phải vào chính nhà đó để bỏ tập kết.
- Sanallite và Big Sanallite: bấm `Z` để làm Fresh Bun hoặc Sanallite Pup, không có thì không đánh được. Chuột phải vào Halo Fountain để nạp lại khiên.
- Chuột phải vào tàu chở quân hoặc lô cốt của mình để cho lính vào. Thợ Justice: chuột phải vào nhà hoặc máy móc bị hỏng của mình để sửa.
- `F5`: lưu nhanh.
- `Ctrl` + số: đặt nhóm. `Shift` + số: thêm quân đang chọn vào nhóm. Số: chọn nhóm, bấm hai lần để nhảy tới.
- Khi bị đánh, bản đồ nhỏ hiện ping: đỏ là nhà, cam là thợ, vàng là lính. `Space`: nhảy tới chỗ báo động mới nhất, bấm tiếp để sang chỗ cũ hơn; không có báo động thì về nhà chính. `Backspace`: về nhà chính.
- Quân ra, nhà xong, nâng cấp xong đều có sóng tròn trên bản đồ nhỏ và trên mặt đất: xanh lá là quân, xanh dương là nhà, tím là nâng cấp. Quân càng lớn thì sóng càng rộng và lâu.
- Quân đứng yên tự ra giúp khi quân hoặc nhà của mình trong tầm nhìn (ít nhất 8 ô) bị đánh. Quân đang giữ vị trí (`H`), đang đi hoặc thợ thì không.
- Chọn nhiều quân thì khung hiện 12 con mỗi trang. Bấm vào một hình để chỉ chọn con đó.
