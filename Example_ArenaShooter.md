# netick_networked_lint_roslyn report

generated: 2026-01-15T09:20:23.4304478Z (UTC)

## Findings

## ArenaPlayer

### Armour

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs`
- type: `int`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `medium`)
- reason: [Networked] is referenced by [OnChanged] callbacks (e.g. Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs:L202); change/event-driven state

#### Reads

- external_other: `Assets/Arena Shooter/Scripts/Pickup.cs:L107`

```text
  105 | 
  106 |         case PickupType.Armour:
> 107 |           player.Armour = Mathf.Min(player.Armour + _armourIncrease, 100);
  108 |           break;
  109 | 
```
- other: `Assets/Arena Shooter/Scripts/Pickup.cs:L107`

```text
  105 | 
  106 |         case PickupType.Armour:
> 107 |           player.Armour = Mathf.Min(player.Armour + _armourIncrease, 100);
  108 |           break;
  109 | 
```
- onchanged: `Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs:L202`

#### Writes

(none)

### Deaths

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs`
- type: `int`
- issue: `NetworkedAudit`
- verdict: `REVIEW` (confidence: `low`)
- reason: [Networked] is referenced outside tick simulation; verify intent

#### Reads

- external_other: `Assets/Arena Shooter/Scripts/Game Mode/GameMode.cs:L267`

```text
  265 |       if (killer == null)
  266 |       {
> 267 |         victim.Deaths++;
  268 |         return;
  269 |       }
```
- other: `Assets/Arena Shooter/Scripts/Game Mode/GameMode.cs:L267`

```text
  265 |       if (killer == null)
  266 |       {
> 267 |         victim.Deaths++;
  268 |         return;
  269 |       }
```

#### Writes

(none)

### Health

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs`
- type: `int`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `medium`)
- reason: [Networked] is referenced by [OnChanged] callbacks (e.g. Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs:L208); change/event-driven state

#### Reads

- resim: `Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs:L167`
  - stack: `ArenaPlayer.NetworkFixedUpdate`

```text
  165 |         return;
  166 | 
> 167 |       if (Health <= 0)
  168 |       {
  169 |         _spawnTimer += Sandbox.ScaledFixedDeltaTime;
```
- external_resim: `Assets/Arena Shooter/Scripts/Character/FirstPersonController.cs:L126`
  - stack: `FirstPersonController.NetworkFixedUpdate`

```text
  124 |     public override void NetworkFixedUpdate()
  125 |     {
> 126 |       if (_player.Health <= 0 || IsProxy)
  127 |         return;
  128 | 
```
- external_other: `Assets/Arena Shooter/Scripts/Pickup.cs:L103`

```text
  101 | 
  102 |         case PickupType.Health:
> 103 |           player.Health = Mathf.Min(player.Health + _healthIncrease, 100);
  104 |           break;
  105 | 
```
- other: `Assets/Arena Shooter/Scripts/Pickup.cs:L103`

```text
  101 | 
  102 |         case PickupType.Health:
> 103 |           player.Health = Mathf.Min(player.Health + _healthIncrease, 100);
  104 |           break;
  105 | 
```
- onchanged: `Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs:L208`

#### Writes

- write 1: `Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs:L174`
  - stack: `ArenaPlayer.NetworkFixedUpdate`

```text
  172 |         {
  173 |           // respawn
> 174 |           Health = 100;
  175 |           _spawnTimer = 0;
  176 |         }
```

### HitmarkerSyncer

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs`
- type: `int`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `medium`)
- reason: [Networked] is referenced by [OnChanged] callbacks (e.g. Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs:L186); change/event-driven state

#### Reads

- other: `Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs:L186`

```text
  184 |     }
  185 | 
> 186 |     [OnChanged(nameof(HitmarkerSyncer))]
  187 |     public void OnHitmarkerSyncerChanged(OnChangedData info)
  188 |     {
```
- onchanged: `Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs:L186`

#### Writes

(none)

### Kills

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs`
- type: `int`
- issue: `NetworkedAudit`
- verdict: `REVIEW` (confidence: `low`)
- reason: [Networked] is referenced outside tick simulation; verify intent

#### Reads

- external_other: `Assets/Arena Shooter/Scripts/Game Mode/GameMode.cs:L271`

```text
  269 |       }
  270 | 
> 271 |       killer.Kills++;
  272 |       victim.Deaths++;
  273 | 
```
- other: `Assets/Arena Shooter/Scripts/Game Mode/GameMode.cs:L271`

```text
  269 |       }
  270 | 
> 271 |       killer.Kills++;
  272 |       victim.Deaths++;
  273 | 
```

#### Writes

(none)

### LastDamagerId

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs`
- type: `int`
- issue: `NetworkedAudit`
- verdict: `REVIEW` (confidence: `low`)
- reason: [Networked] is referenced outside tick simulation; verify intent

#### Reads


#### Writes

(none)

### _spawnTimer

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs`
- type: `float`
- issue: `MissingNetworked`
- verdict: `IGNORE_OK` (confidence: `medium`)
- reason: Per-tick temporary: written before use in the same sim method (local-variable candidate)

#### Reads


#### Writes

- write 1: `Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs:L169`
  - stack: `ArenaPlayer.NetworkFixedUpdate`

```text
  167 |       if (Health <= 0)
  168 |       {
> 169 |         _spawnTimer += Sandbox.ScaledFixedDeltaTime;
  170 | 
  171 |         if (_spawnTimer >= _timeToRespawn)
```
- write 2: `Assets/Arena Shooter/Scripts/Character/ArenaPlayer.cs:L175`
  - stack: `ArenaPlayer.NetworkFixedUpdate`

```text
  173 |           // respawn
  174 |           Health = 100;
> 175 |           _spawnTimer = 0;
  176 |         }
  177 |       }
```

## Block

### Visible

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Netick/Samples~/Bomberman/Scripts/Block.cs`
- type: `NetworkBool`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `medium`)
- reason: [Networked] is referenced by [OnChanged] callbacks (e.g. Assets/Netick/Samples~/Bomberman/Scripts/Block.cs:L13); change/event-driven state

#### Reads

- other: `Assets/Netick/Samples~/Bomberman/Scripts/Block.cs:L13`

```text
  11 |     public NetworkBool Visible { get; set; } = true;
  12 | 
> 13 |     [OnChanged(nameof(Visible))]
  14 |     private void OnVisibleChanged(OnChangedData onChangedData)
  15 |     {
```
- onchanged: `Assets/Netick/Samples~/Bomberman/Scripts/Block.cs:L13`

#### Writes

(none)

## BombermanController

### Alive

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Netick/Samples~/Bomberman/Scripts/BombermanController.cs`
- type: `NetworkBool`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `medium`)
- reason: [Networked] is referenced by [OnChanged] callbacks (e.g. Assets/Netick/Samples~/Bomberman/Scripts/BombermanController.cs:L120); change/event-driven state

#### Reads

- resim: `Assets/Netick/Samples~/Bomberman/Scripts/BombermanController.cs:L54`
  - stack: `BombermanController.NetworkFixedUpdate`

```text
  52 |     public override void NetworkFixedUpdate()
  53 |     {
> 54 |       if (!Alive)
  55 |         return;
  56 | 
```
- other: `Assets/Netick/Samples~/Bomberman/Scripts/BombermanController.cs:L120`

```text
  118 |     }
  119 | 
> 120 |     [OnChanged(nameof(Alive))]
  121 |     private void OnAliveChanged(OnChangedData onChangedData)
  122 |     {
```
- onchanged: `Assets/Netick/Samples~/Bomberman/Scripts/BombermanController.cs:L120`

#### Writes

(none)

### BombPowerUpTimer

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Netick/Samples~/Bomberman/Scripts/BombermanController.cs`
- type: `float`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `high`)
- reason: [Networked] is read in resim code (rollback-critical)

#### Reads

- resim: `Assets/Netick/Samples~/Bomberman/Scripts/BombermanController.cs:L64`
  - stack: `BombermanController.NetworkFixedUpdate`

```text
  62 |         _lastInput.Movement = new Vector3(Mathf.Clamp(_lastInput.Movement.x, -1f, 1f), Mathf.Clamp(_lastInput.Movement.y, -1f, 1f));
  63 | 
> 64 |         if (BombPowerUpTimer > 0)
  65 |           BombPowerUpTimer -= Sandbox.FixedDeltaTime;
  66 |         else
```

#### Writes

- write 1: `Assets/Netick/Samples~/Bomberman/Scripts/BombermanController.cs:L65`
  - stack: `BombermanController.NetworkFixedUpdate`

```text
  63 | 
  64 |         if (BombPowerUpTimer > 0)
> 65 |           BombPowerUpTimer -= Sandbox.FixedDeltaTime;
  66 |         else
  67 |           MaxBombs = 1;
```

### MaxBombs

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Netick/Samples~/Bomberman/Scripts/BombermanController.cs`
- type: `int`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `high`)
- reason: [Networked] is read in resim code (rollback-critical)

#### Reads

- resim: `Assets/Netick/Samples~/Bomberman/Scripts/BombermanController.cs:L80`
  - stack: `BombermanController.NetworkFixedUpdate`

```text
  78 |         transform.position = new Vector3(transform.position.x, transform.position.y, 0f);
  79 | 
> 80 |         if (IsServer && _lastInput.PlantBomb && SpawnedBombs.Count < MaxBombs)
  81 |         {
  82 |           // round the bomb pos so that it snaps to the nearest square.
```

#### Writes

- write 1: `Assets/Netick/Samples~/Bomberman/Scripts/BombermanController.cs:L67`
  - stack: `BombermanController.NetworkFixedUpdate`

```text
  65 |           BombPowerUpTimer -= Sandbox.FixedDeltaTime;
  66 |         else
> 67 |           MaxBombs = 1;
  68 | 
  69 |         if (SpeedPowerUpTimer > 0)
```

### Score

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Netick/Samples~/Bomberman/Scripts/BombermanController.cs`
- type: `int`
- issue: `NetworkedAudit`
- verdict: `MAYBE_UNNEEDED` (confidence: `low`)
- reason: [Networked] has no reads found in scanned files

#### Reads


#### Writes

(none)

### SpeedPowerUpTimer

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Netick/Samples~/Bomberman/Scripts/BombermanController.cs`
- type: `float`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `high`)
- reason: [Networked] is read in resim code (rollback-critical)

#### Reads

- resim: `Assets/Netick/Samples~/Bomberman/Scripts/BombermanController.cs:L69`
  - stack: `BombermanController.NetworkFixedUpdate`

```text
  67 |           MaxBombs = 1;
  68 | 
> 69 |         if (SpeedPowerUpTimer > 0)
  70 |           SpeedPowerUpTimer -= Sandbox.FixedDeltaTime;
  71 | 
```

#### Writes

- write 1: `Assets/Netick/Samples~/Bomberman/Scripts/BombermanController.cs:L70`
  - stack: `BombermanController.NetworkFixedUpdate`

```text
  68 | 
  69 |         if (SpeedPowerUpTimer > 0)
> 70 |           SpeedPowerUpTimer -= Sandbox.FixedDeltaTime;
  71 | 
  72 |         var hasSpeedBoost = SpeedPowerUpTimer > 0;
```

## BombermanInput

### Movement

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Netick/Samples~/Bomberman/Scripts/BombermanInput.cs`
- type: `Vector2`
- issue: `NonNetworkBehaviourState`
- verdict: `MUST_NETWORKED` (confidence: `high`)
- reason: Rollback-critical state is read during resim, but the declaring type is not a NetworkBehaviour. Netick cannot rollback this member via [Networked]; move this state into a NetworkBehaviour [Networked] property or refactor to be deterministic without stored state.

#### Reads

- external_resim: `Assets/Netick/Samples~/Bomberman/Scripts/BombermanController.cs:L62`
  - stack: `BombermanController.NetworkFixedUpdate`

```text
  60 |       {
  61 |         // clamp movement inputs.
> 62 |         _lastInput.Movement = new Vector3(Mathf.Clamp(_lastInput.Movement.x, -1f, 1f), Mathf.Clamp(_lastInput.Movement.y, -1f, 1f));
  63 | 
  64 |         if (BombPowerUpTimer > 0)
```

#### Writes

- write 1: `Assets/Netick/Samples~/Bomberman/Scripts/BombermanController.cs:L62`
  - stack: `BombermanController.NetworkFixedUpdate`

```text
  60 |       {
  61 |         // clamp movement inputs.
> 62 |         _lastInput.Movement = new Vector3(Mathf.Clamp(_lastInput.Movement.x, -1f, 1f), Mathf.Clamp(_lastInput.Movement.y, -1f, 1f));
  63 | 
  64 |         if (BombPowerUpTimer > 0)
```

## FPSController

### YawPitch

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Netick/Samples~/First Person Shooter/Scripts/FPSController.cs`
- type: `Vector2`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `medium`)
- reason: [Networked] is referenced by [OnChanged] callbacks (e.g. Assets/Netick/Samples~/First Person Shooter/Scripts/FPSController.cs:L94); change/event-driven state

#### Reads

- resim: `Assets/Netick/Samples~/First Person Shooter/Scripts/FPSController.cs:L80`
  - stack: `FPSController.NetworkFixedUpdate -> FPSController.MoveAndRotate`

```text
  78 | 
  79 |       // rotation.
> 80 |       YawPitch = ClampAngles(YawPitch.x + input.YawPitch.x, YawPitch.y + input.YawPitch.y);
  81 |       ApplyRotations(YawPitch, false);
  82 | 
```
- render: `Assets/Netick/Samples~/First Person Shooter/Scripts/FPSController.cs:L103`

```text
  101 |     {
  102 |       if (!IsInputSource)
> 103 |         ApplyRotations(YawPitch, true);
  104 |     }
  105 | 
```
- other: `Assets/Netick/Samples~/First Person Shooter/Scripts/FPSController.cs:L94`

```text
  92 | 
  93 | 
> 94 |     [OnChanged(nameof(YawPitch), invokeDuringResimulation: true)]
  95 |     private void OnYawPitchChanged(OnChangedData onChanged)
  96 |     {
```
- onchanged: `Assets/Netick/Samples~/First Person Shooter/Scripts/FPSController.cs:L94`

#### Writes

- write 1: `Assets/Netick/Samples~/First Person Shooter/Scripts/FPSController.cs:L80`
  - stack: `FPSController.NetworkFixedUpdate -> FPSController.MoveAndRotate`

```text
  78 | 
  79 |       // rotation.
> 80 |       YawPitch = ClampAngles(YawPitch.x + input.YawPitch.x, YawPitch.y + input.YawPitch.y);
  81 |       ApplyRotations(YawPitch, false);
  82 | 
```

### _camAngles

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Netick/Samples~/First Person Shooter/Scripts/FPSController.cs`
- type: `Vector2`
- issue: `MissingNetworked`
- verdict: `REVIEW` (confidence: `low`)
- reason: Read in non-sim methods (cannot prove rollback safety)

#### Reads

- other: `Assets/Netick/Samples~/First Person Shooter/Scripts/FPSController.cs:L62`

```text
  60 | 
  61 |       // we apply the rotation in update too to have smooth camera control.
> 62 |       _camAngles = ClampAngles(_camAngles.x + mouseInputs.x, _camAngles.y + mouseInputs.y);
  63 |       ApplyRotations(_camAngles, false);
  64 |     }
```

#### Writes

- write 1: `Assets/Netick/Samples~/First Person Shooter/Scripts/FPSController.cs:L116`
  - stack: `FPSController.NetworkFixedUpdate -> FPSController.MoveAndRotate -> FPSController.ApplyRotations`

```text
  114 |       // on the weapon/camera holder, we apply the pitch angle.
  115 |       _cameraParent.localEulerAngles = new Vector3(camAngles.y, 0, 0);
> 116 |       _camAngles = camAngles;
  117 |     }
  118 | 
```

## FPSInput

### Movement

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Netick/Samples~/First Person Shooter/Scripts/FPSInput.cs`
- type: `Vector2`
- issue: `NonNetworkBehaviourState`
- verdict: `MUST_NETWORKED` (confidence: `high`)
- reason: Rollback-critical state is read during resim, but the declaring type is not a NetworkBehaviour. Netick cannot rollback this member via [Networked]; move this state into a NetworkBehaviour [Networked] property or refactor to be deterministic without stored state.

#### Reads

- external_resim: `Assets/Netick/Samples~/First Person Shooter/Scripts/FPSController.cs:L77`
  - stack: `FPSController.NetworkFixedUpdate -> FPSController.MoveAndRotate`

```text
  75 |     {
  76 |       // clamp movement inputs. 
> 77 |       input.Movement = new Vector3(Mathf.Clamp(input.Movement.x, -1f, 1f), Mathf.Clamp(input.Movement.y, -1f, 1f));
  78 | 
  79 |       // rotation.
```

#### Writes

- write 1: `Assets/Netick/Samples~/First Person Shooter/Scripts/FPSController.cs:L77`
  - stack: `FPSController.NetworkFixedUpdate -> FPSController.MoveAndRotate`

```text
  75 |     {
  76 |       // clamp movement inputs. 
> 77 |       input.Movement = new Vector3(Mathf.Clamp(input.Movement.x, -1f, 1f), Mathf.Clamp(input.Movement.y, -1f, 1f));
  78 | 
  79 |       // rotation.
```

## GameMode

### Time

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Game Mode/GameMode.cs`
- type: `float`
- issue: `NetworkedAudit`
- verdict: `REVIEW` (confidence: `low`)
- reason: [Networked] is referenced outside tick simulation; verify intent

#### Reads

- external_other: `Assets/Arena Shooter/Scripts/UI/UITeamDeathmatch.cs:L138`

```text
  136 |     public void UpdateTime()
  137 |     {
> 138 |       var time = _TDM.Time;
  139 |       _time.text = (time / 60).ToString("00") + ":" + (time % 60).ToString("00");
  140 |     }
```
- other: `Assets/Arena Shooter/Scripts/UI/UITeamDeathmatch.cs:L138`

```text
  136 |     public void UpdateTime()
  137 |     {
> 138 |       var time = _TDM.Time;
  139 |       _time.text = (time / 60).ToString("00") + ":" + (time % 60).ToString("00");
  140 |     }
```

#### Writes

- write 1: `Assets/Arena Shooter/Scripts/Game Mode/GameMode.cs:L128`
  - stack: `GameMode.NetworkFixedUpdate`

```text
  126 | 
  127 |       if (IsServer && State == RoundState.Started)
> 128 |         Time += Sandbox.ScaledFixedDeltaTime;
  129 |     }
  130 | 
```

### TimeToStart

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Game Mode/GameMode.cs`
- type: `float`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `high`)
- reason: [Networked] is read in resim code (rollback-critical)

#### Reads

- resim: `Assets/Arena Shooter/Scripts/Game Mode/TwoTeamGameMode.cs:L89`
  - stack: `TwoTeamGameMode.NetworkFixedUpdate`

```text
  87 |         TimeToStart -= Sandbox.ScaledFixedDeltaTime;
  88 | 
> 89 |         if (TimeToStart <= 0)
  90 |           State = RoundState.Started;
  91 |       }
```
- external_resim: `Assets/Arena Shooter/Scripts/Game Mode/TwoTeamGameMode.cs:L89`
  - stack: `TwoTeamGameMode.NetworkFixedUpdate`

```text
  87 |         TimeToStart -= Sandbox.ScaledFixedDeltaTime;
  88 | 
> 89 |         if (TimeToStart <= 0)
  90 |           State = RoundState.Started;
  91 |       }
```
- external_other: `Assets/Arena Shooter/Scripts/UI/UIGameOver.cs:L71`

```text
  69 |       if (_GM.State == RoundState.Ended)
  70 |       {
> 71 |         _gameOverTitle.text = $"Next game starts in {(int)_GM.TimeToStart} seconds";
  72 |         _winnerTitle.text   = $"{_GM.Winner} Team Won";
  73 |       }
```
- other: `Assets/Arena Shooter/Scripts/UI/UIGameOver.cs:L71`

```text
  69 |       if (_GM.State == RoundState.Ended)
  70 |       {
> 71 |         _gameOverTitle.text = $"Next game starts in {(int)_GM.TimeToStart} seconds";
  72 |         _winnerTitle.text   = $"{_GM.Winner} Team Won";
  73 |       }
```

#### Writes

- write 1: `Assets/Arena Shooter/Scripts/Game Mode/TwoTeamGameMode.cs:L87`
  - stack: `TwoTeamGameMode.NetworkFixedUpdate`

```text
  85 |       if (IsServer && State == RoundState.Ended)
  86 |       {
> 87 |         TimeToStart -= Sandbox.ScaledFixedDeltaTime;
  88 | 
  89 |         if (TimeToStart <= 0)
```

## NetworkCharacterController

### IsGrounded

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Character/NetworkCharacterController.cs`
- type: `NetworkBool`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `medium`)
- reason: [Networked] is referenced by [OnChanged] callbacks (e.g. Assets/Arena Shooter/Scripts/Character/NetworkCharacterController.cs:L107); change/event-driven state

#### Reads

- resim: `Assets/Arena Shooter/Scripts/Character/FirstPersonController.cs:L144`
  - stack: `FirstPersonController.NetworkFixedUpdate`

```text
  142 |       Vector3 targetVelocity = transform.TransformVector(Vector3.right * input.Movement.x + Vector3.forward * input.Movement.y) * WalkingSpeed * sprintMultiplier;
  143 | 
> 144 |       bool groundedPreMove   = _NCC.IsGrounded;
  145 |       Vector3 _velocity      = _NCC.Velocity;
  146 |       _velocity.y            = 0;
```
- external_resim: `Assets/Arena Shooter/Scripts/Character/FirstPersonController.cs:L144`
  - stack: `FirstPersonController.NetworkFixedUpdate`

```text
  142 |       Vector3 targetVelocity = transform.TransformVector(Vector3.right * input.Movement.x + Vector3.forward * input.Movement.y) * WalkingSpeed * sprintMultiplier;
  143 | 
> 144 |       bool groundedPreMove   = _NCC.IsGrounded;
  145 |       Vector3 _velocity      = _NCC.Velocity;
  146 |       _velocity.y            = 0;
```
- external_other: `Assets/Arena Shooter/Scripts/Character/CharacterAudioController.cs:L86`

```text
  84 |         return;
  85 | 
> 86 |       if (_NCC.IsGrounded && new Vector2(_NCC.Velocity.x, _NCC.Velocity.z).magnitude > 0.3f)
  87 |       {
  88 |         _footstepsAudioSource.volume = Mathf.Lerp(_footstepsAudioSource.volume, _footstepsVolume, 10f * Time.deltaTime);
```
- other: `Assets/Arena Shooter/Scripts/Character/CharacterAudioController.cs:L86`

```text
  84 |         return;
  85 | 
> 86 |       if (_NCC.IsGrounded && new Vector2(_NCC.Velocity.x, _NCC.Velocity.z).magnitude > 0.3f)
  87 |       {
  88 |         _footstepsAudioSource.volume = Mathf.Lerp(_footstepsAudioSource.volume, _footstepsVolume, 10f * Time.deltaTime);
```
- onchanged: `Assets/Arena Shooter/Scripts/Character/NetworkCharacterController.cs:L107`

#### Writes

(none)

### Position

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Character/NetworkCharacterController.cs`
- type: `Vector3`
- issue: `NetworkedAudit`
- verdict: `REVIEW` (confidence: `low`)
- reason: [Networked] is referenced outside tick simulation; verify intent

#### Reads

- other: `Assets/Arena Shooter/Scripts/Character/NetworkCharacterController.cs:L41`

```text
  39 |     public override void NetworkStart()
  40 |     {
> 41 |       _positionInterpolator = FindInterpolator(nameof(Position));
  42 |       Position              = transform.position;
  43 |       YawPitch              = default;
```

#### Writes

(none)

### Velocity

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Character/NetworkCharacterController.cs`
- type: `Vector3`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `high`)
- reason: [Networked] is read in resim code (rollback-critical)

#### Reads

- resim: `Assets/Arena Shooter/Scripts/Character/FirstPersonController.cs:L145`
  - stack: `FirstPersonController.NetworkFixedUpdate`

```text
  143 | 
  144 |       bool groundedPreMove   = _NCC.IsGrounded;
> 145 |       Vector3 _velocity      = _NCC.Velocity;
  146 |       _velocity.y            = 0;
  147 | 
```
- external_resim: `Assets/Arena Shooter/Scripts/Character/FirstPersonController.cs:L145`
  - stack: `FirstPersonController.NetworkFixedUpdate`

```text
  143 | 
  144 |       bool groundedPreMove   = _NCC.IsGrounded;
> 145 |       Vector3 _velocity      = _NCC.Velocity;
  146 |       _velocity.y            = 0;
  147 | 
```
- external_other: `Assets/Arena Shooter/Scripts/Character/CharacterAudioController.cs:L86`

```text
  84 |         return;
  85 | 
> 86 |       if (_NCC.IsGrounded && new Vector2(_NCC.Velocity.x, _NCC.Velocity.z).magnitude > 0.3f)
  87 |       {
  88 |         _footstepsAudioSource.volume = Mathf.Lerp(_footstepsAudioSource.volume, _footstepsVolume, 10f * Time.deltaTime);
```
- other: `Assets/Arena Shooter/Scripts/Character/CharacterAudioController.cs:L86`

```text
  84 |         return;
  85 | 
> 86 |       if (_NCC.IsGrounded && new Vector2(_NCC.Velocity.x, _NCC.Velocity.z).magnitude > 0.3f)
  87 |       {
  88 |         _footstepsAudioSource.volume = Mathf.Lerp(_footstepsAudioSource.volume, _footstepsVolume, 10f * Time.deltaTime);
```

#### Writes

- write 1: `Assets/Arena Shooter/Scripts/Character/FirstPersonController.cs:L162`
  - stack: `FirstPersonController.NetworkFixedUpdate`

```text
  160 |       // move
  161 |       _CC.Move((_velocity) * Sandbox.FixedDeltaTime);
> 162 |       _NCC.Velocity = _velocity;
  163 | 
  164 |       ControlFPSMovementAnimation(input);
```

### YawPitch

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Character/NetworkCharacterController.cs`
- type: `Vector2`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `medium`)
- reason: [Networked] is referenced by [OnChanged] callbacks (e.g. Assets/Arena Shooter/Scripts/Character/NetworkCharacterController.cs:L88); change/event-driven state

#### Reads

- resim: `Assets/Arena Shooter/Scripts/Character/NetworkCharacterController.cs:L83`
  - stack: `FirstPersonController.NetworkFixedUpdate -> NetworkCharacterController.Rotate`

```text
  81 |     public void Rotate(Vector2 yawPitch)
  82 |     {
> 83 |       YawPitch = Utils.ClampAngles(YawPitch.x + yawPitch.x, YawPitch.y + yawPitch.y);
  84 |       ApplyRotations(YawPitch);
  85 |       _lookAnglesLocal = YawPitch;
```
- external_resim: `Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L144`
  - stack: `RangedGun.NetworkFixedUpdate`

```text
  142 |       else if (hasInput)
  143 |       {
> 144 |         _shootDir  = Quaternion.Euler(_NCC.YawPitch.y, _NCC.YawPitch.x, 0) * Vector3.forward;
  145 |         _shootPos  = _NCC.transform.TransformPoint(_cameraParent.localPosition) + _shootDir * 1.2f;
  146 |         IsShooting = input.Shoot;
```
- render: `Assets/Arena Shooter/Scripts/Character/NetworkCharacterController.cs:L68`

```text
  66 |     {
  67 |       if (!IsInputSource)
> 68 |         ApplyRotations(YawPitch);
  69 | 
  70 |       float teleportDistance = 50;
```
- other: `Assets/Arena Shooter/Scripts/Character/NetworkCharacterController.cs:L88`

```text
  86 |     }
  87 | 
> 88 |     [OnChanged(nameof(YawPitch), invokeDuringResimulation: true)]
  89 |     private void OnLookAnglesChanged(OnChangedData info)
  90 |     {
```
- onchanged: `Assets/Arena Shooter/Scripts/Character/NetworkCharacterController.cs:L88`

#### Writes

- write 1: `Assets/Arena Shooter/Scripts/Character/NetworkCharacterController.cs:L83`
  - stack: `FirstPersonController.NetworkFixedUpdate -> NetworkCharacterController.Rotate`

```text
  81 |     public void Rotate(Vector2 yawPitch)
  82 |     {
> 83 |       YawPitch = Utils.ClampAngles(YawPitch.x + yawPitch.x, YawPitch.y + yawPitch.y);
  84 |       ApplyRotations(YawPitch);
  85 |       _lookAnglesLocal = YawPitch;
```

### _lookAnglesLocal

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Character/NetworkCharacterController.cs`
- type: `Vector2`
- issue: `MissingNetworked`
- verdict: `REVIEW` (confidence: `low`)
- reason: Read in non-sim methods (cannot prove rollback safety)

#### Reads

- other: `Assets/Arena Shooter/Scripts/Character/NetworkCharacterController.cs:L98`

```text
   96 |     {
   97 |       _lookAnglesLocal = Utils.ClampAngles(YawPitch.x + angles.x, YawPitch.y + angles.y);
>  98 |       ApplyRotations(_lookAnglesLocal);
   99 |     }
  100 | 
```

#### Writes

- write 1: `Assets/Arena Shooter/Scripts/Character/NetworkCharacterController.cs:L85`
  - stack: `FirstPersonController.NetworkFixedUpdate -> NetworkCharacterController.Rotate`

```text
  83 |       YawPitch = Utils.ClampAngles(YawPitch.x + yawPitch.x, YawPitch.y + yawPitch.y);
  84 |       ApplyRotations(YawPitch);
> 85 |       _lookAnglesLocal = YawPitch;
  86 |     }
  87 | 
```

## Pickup

### Shown

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Pickup.cs`
- type: `NetworkBool`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `medium`)
- reason: [Networked] is referenced by [OnChanged] callbacks (e.g. Assets/Arena Shooter/Scripts/Pickup.cs:L135); change/event-driven state

#### Reads

- resim: `Assets/Arena Shooter/Scripts/Pickup.cs:L73`
  - stack: `Pickup.NetworkFixedUpdate`

```text
  71 |         return;
  72 | 
> 73 |       if (!Shown)
  74 |       {
  75 |         var newTime = _timer + Sandbox.ScaledFixedDeltaTime;
```
- other: `Assets/Arena Shooter/Scripts/Pickup.cs:L60`

```text
  58 |       if (_type == PickupType.Weapon)
  59 |       {
> 60 |         _weapons[WeaponIndex].SetVisibility(Sandbox, Shown);
  61 |         _weapons[WeaponIndex].SetVisibility(Sandbox, Shown);
  62 |       }
```
- onchanged: `Assets/Arena Shooter/Scripts/Pickup.cs:L135`

#### Writes

- write 1: `Assets/Arena Shooter/Scripts/Pickup.cs:L80`
  - stack: `Pickup.NetworkFixedUpdate`

```text
  78 |         {
  79 |           newTime = 0;
> 80 |           Shown = true;
  81 |         }
  82 | 
```

### WeaponIndex

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Pickup.cs`
- type: `int`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `medium`)
- reason: [Networked] is referenced by [OnChanged] callbacks (e.g. Assets/Arena Shooter/Scripts/Pickup.cs:L123); change/event-driven state

#### Reads

- other: `Assets/Arena Shooter/Scripts/Pickup.cs:L60`

```text
  58 |       if (_type == PickupType.Weapon)
  59 |       {
> 60 |         _weapons[WeaponIndex].SetVisibility(Sandbox, Shown);
  61 |         _weapons[WeaponIndex].SetVisibility(Sandbox, Shown);
  62 |       }
```
- onchanged: `Assets/Arena Shooter/Scripts/Pickup.cs:L123`

#### Writes

(none)

### _timer

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Pickup.cs`
- type: `float`
- issue: `MissingNetworked`
- verdict: `MUST_NETWORKED` (confidence: `high`)
- reason: Read in resim code (rollback-critical)

#### Reads

- resim: `Assets/Arena Shooter/Scripts/Pickup.cs:L75`
  - stack: `Pickup.NetworkFixedUpdate`

```text
  73 |       if (!Shown)
  74 |       {
> 75 |         var newTime = _timer + Sandbox.ScaledFixedDeltaTime;
  76 | 
  77 |         if (newTime >= _rechargeTime)
```

#### Writes

- write 1: `Assets/Arena Shooter/Scripts/Pickup.cs:L83`
  - stack: `Pickup.NetworkFixedUpdate`

```text
  81 |         }
  82 | 
> 83 |         _timer = newTime;
  84 |       }
  85 |     }
```

## RangedGun

### Ammo

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs`
- type: `int`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `high`)
- reason: [Networked] is read in resim code (rollback-critical)

#### Reads

- resim: `Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L187`
  - stack: `RangedGun.NetworkFixedUpdate -> RangedGun.HandleShooting`

```text
  185 |       var isTimeToShot  = Sandbox.TickToTime(Sandbox.Tick - LastShotTick) * Time.timeScale >= period;
  186 | 
> 187 |       if (shoot && isTimeToShot && ((Ammo > 0 || Ammo == -1)))
  188 |       {
  189 |         LastShotTick = Sandbox.Tick;
```
- external_other: `Assets/Arena Shooter/Scripts/UI/UIPlayerHUD.cs:L96`

```text
  94 |       }
  95 | 
> 96 |       int ammo = _weaponManager.SelectedWeapon.Ammo;
  97 | 
  98 |       if (ammo == -1)
```
- other: `Assets/Arena Shooter/Scripts/UI/UIPlayerHUD.cs:L96`

```text
  94 |       }
  95 | 
> 96 |       int ammo = _weaponManager.SelectedWeapon.Ammo;
  97 | 
  98 |       if (ammo == -1)
```

#### Writes

- write 1: `Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L203`
  - stack: `RangedGun.NetworkFixedUpdate -> RangedGun.HandleShooting`

```text
  201 |         {
  202 |           if (Ammo > 0)
> 203 |             Ammo--;
  204 |         }
  205 |        
```

### HasWeapon

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs`
- type: `NetworkBool`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `medium`)
- reason: [Networked] is referenced by [OnChanged] callbacks (e.g. Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L219); change/event-driven state

#### Reads

- other: `Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L219`

```text
  217 |     }
  218 | 
> 219 |     [OnChanged(nameof(HasWeapon), invokeDuringResimulation:true)]
  220 |     public void OnHasWeaponChanged(OnChangedData info)
  221 |     {
```
- onchanged: `Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L219`

#### Writes

(none)

### IsShooting

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs`
- type: `NetworkBool`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `medium`)
- reason: [Networked] is referenced by [OnChanged] callbacks (e.g. Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L228); change/event-driven state

#### Reads

- resim: `Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L154`
  - stack: `RangedGun.NetworkFixedUpdate`

```text
  152 |         IsShooting = false;
  153 | 
> 154 |       HandleShooting(IsShooting);
  155 |     }
  156 | 
```
- other: `Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L228`

```text
  226 |     }
  227 | 
> 228 |     [OnChanged(nameof(IsShooting), invokeDuringResimulation:true)]
  229 |     public void OnIsShootingChanged(OnChangedData info)
  230 |     {
```
- onchanged: `Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L228`

#### Writes

- write 1: `Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L146`
  - stack: `RangedGun.NetworkFixedUpdate`

```text
  144 |         _shootDir  = Quaternion.Euler(_NCC.YawPitch.y, _NCC.YawPitch.x, 0) * Vector3.forward;
  145 |         _shootPos  = _NCC.transform.TransformPoint(_cameraParent.localPosition) + _shootDir * 1.2f;
> 146 |         IsShooting = input.Shoot;
  147 |       }
  148 | 
```
- write 2: `Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L152`
  - stack: `RangedGun.NetworkFixedUpdate`

```text
  150 | 
  151 |       else
> 152 |         IsShooting = false;
  153 | 
  154 |       HandleShooting(IsShooting);
```

### TimeSinceStartedShooting

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs`
- type: `float`
- issue: `MissingNetworked`
- verdict: `REVIEW` (confidence: `low`)
- reason: Read in non-sim methods (cannot prove rollback safety)

#### Reads

- external_other: `Assets/Arena Shooter/Scripts/Weapon/GunAudio.cs:L47`

```text
  45 |     public virtual void OnShooting()
  46 |     {
> 47 |       _shootAudioSource.pitch = _startPitch + _pitchCurve.Evaluate(_rangedGun.TimeSinceStartedShooting * _pitchCurveScale) + Random.Range(0, 0.3f);
  48 |       _shootAudioSource.NetworkPlay(_rangedGun.Sandbox);
  49 |     }
```
- other: `Assets/Arena Shooter/Scripts/Weapon/GunAudio.cs:L47`

```text
  45 |     public virtual void OnShooting()
  46 |     {
> 47 |       _shootAudioSource.pitch = _startPitch + _pitchCurve.Evaluate(_rangedGun.TimeSinceStartedShooting * _pitchCurveScale) + Random.Range(0, 0.3f);
  48 |       _shootAudioSource.NetworkPlay(_rangedGun.Sandbox);
  49 |     }
```

#### Writes

- write 1: `Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L213`
  - stack: `RangedGun.NetworkFixedUpdate -> RangedGun.HandleShooting`

```text
  211 |       {
  212 |         if (shoot)
> 213 |           TimeSinceStartedShooting += Sandbox.ScaledFixedDeltaTime;
  214 |         else
  215 |           TimeSinceStartedShooting = 0;
```
- write 2: `Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L215`
  - stack: `RangedGun.NetworkFixedUpdate -> RangedGun.HandleShooting`

```text
  213 |           TimeSinceStartedShooting += Sandbox.ScaledFixedDeltaTime;
  214 |         else
> 215 |           TimeSinceStartedShooting = 0;
  216 |       }
  217 |     }
```

### _shootDir

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs`
- type: `Vector3`
- issue: `MissingNetworked`
- verdict: `IGNORE_OK` (confidence: `medium`)
- reason: Read only when not resimulating (guarded by !IsResimulating)

#### Reads


#### Writes

- write 1: `Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L136`
  - stack: `RangedGun.NetworkFixedUpdate`

```text
  134 |       if (IsProxy)
  135 |       {
> 136 |         _shootDir  = _cameraParent.forward;
  137 |         _shootPos  = _cameraParent.position + _shootDir * 1.2f;
  138 |       }
```
- write 2: `Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L144`
  - stack: `RangedGun.NetworkFixedUpdate`

```text
  142 |       else if (hasInput)
  143 |       {
> 144 |         _shootDir  = Quaternion.Euler(_NCC.YawPitch.y, _NCC.YawPitch.x, 0) * Vector3.forward;
  145 |         _shootPos  = _NCC.transform.TransformPoint(_cameraParent.localPosition) + _shootDir * 1.2f;
  146 |         IsShooting = input.Shoot;
```

### _shootPos

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs`
- type: `Vector3`
- issue: `MissingNetworked`
- verdict: `IGNORE_OK` (confidence: `medium`)
- reason: Read only when not resimulating (guarded by !IsResimulating)

#### Reads


#### Writes

- write 1: `Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L137`
  - stack: `RangedGun.NetworkFixedUpdate`

```text
  135 |       {
  136 |         _shootDir  = _cameraParent.forward;
> 137 |         _shootPos  = _cameraParent.position + _shootDir * 1.2f;
  138 |       }
  139 | 
```
- write 2: `Assets/Arena Shooter/Scripts/Weapon/RangedGun.cs:L145`
  - stack: `RangedGun.NetworkFixedUpdate`

```text
  143 |       {
  144 |         _shootDir  = Quaternion.Euler(_NCC.YawPitch.y, _NCC.YawPitch.x, 0) * Vector3.forward;
> 145 |         _shootPos  = _NCC.transform.TransformPoint(_cameraParent.localPosition) + _shootDir * 1.2f;
  146 |         IsShooting = input.Shoot;
  147 |       }
```

## TeamDeathmatch

### BlueTeamKills

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Game Mode/TeamDeathmatch.cs`
- type: `int`
- issue: `NetworkedAudit`
- verdict: `REVIEW` (confidence: `low`)
- reason: [Networked] is referenced outside tick simulation; verify intent

#### Reads

- external_other: `Assets/Arena Shooter/Scripts/UI/UITeamDeathmatch.cs:L133`

```text
  131 |     {
  132 |       _teamRedKills.text  = _TDM.RedTeamKills.ToString();
> 133 |       _teamBlueKills.text = _TDM.BlueTeamKills.ToString();
  134 |     }
  135 | 
```
- other: `Assets/Arena Shooter/Scripts/Game Mode/TeamDeathmatch.cs:L29`

```text
  27 | 
  28 |       if (killer.Team == PlayerTeam.Blue)
> 29 |         BlueTeamKills++;
  30 |       else
  31 |         RedTeamKills++;
```

#### Writes

(none)

### RedTeamKills

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Game Mode/TeamDeathmatch.cs`
- type: `int`
- issue: `NetworkedAudit`
- verdict: `REVIEW` (confidence: `low`)
- reason: [Networked] is referenced outside tick simulation; verify intent

#### Reads

- external_other: `Assets/Arena Shooter/Scripts/UI/UITeamDeathmatch.cs:L132`

```text
  130 |     public void UpdateKills()
  131 |     {
> 132 |       _teamRedKills.text  = _TDM.RedTeamKills.ToString();
  133 |       _teamBlueKills.text = _TDM.BlueTeamKills.ToString();
  134 |     }
```
- other: `Assets/Arena Shooter/Scripts/Game Mode/TeamDeathmatch.cs:L31`

```text
  29 |         BlueTeamKills++;
  30 |       else
> 31 |         RedTeamKills++;
  32 | 
  33 |       if (BlueTeamKills >= _killsToWin)
```

#### Writes

(none)

## WeaponManager

### SelectedWeaponIndex

- file: `D:/Unity/Projects/NetickArenaShooter-main/Assets/Arena Shooter/Scripts/Weapon/WeaponManager.cs`
- type: `int`
- issue: `NetworkedAudit`
- verdict: `KEEP_NETWORKED` (confidence: `medium`)
- reason: [Networked] is referenced by [OnChanged] callbacks (e.g. Assets/Arena Shooter/Scripts/Weapon/WeaponManager.cs:L153); change/event-driven state

#### Reads

- resim: `Assets/Arena Shooter/Scripts/Weapon/WeaponManager.cs:L67`
  - stack: `WeaponManager.NetworkFixedUpdate -> WeaponManager.SwitchToNextWeapon`

```text
  65 |     public void SwitchToNextWeapon(float weaponSwitchInput)
  66 |     {
> 67 |       int index = SelectedWeaponIndex;
  68 | 
  69 |       while (true)
```
- external_other: `Assets/Arena Shooter/Scripts/UI/UIPlayerHUD.cs:L81`

```text
  79 |         _weaponsImages[lastIndex].SetEnabled(_player.Sandbox, false);
  80 | 
> 81 |       if (_weaponManager.SelectedWeaponIndex != -1)
  82 |         _weaponsImages[_weaponManager.SelectedWeaponIndex].SetEnabled(_player.Sandbox, true);
  83 |     }
```
- other: `Assets/Arena Shooter/Scripts/UI/UIPlayerHUD.cs:L81`

```text
  79 |         _weaponsImages[lastIndex].SetEnabled(_player.Sandbox, false);
  80 | 
> 81 |       if (_weaponManager.SelectedWeaponIndex != -1)
  82 |         _weaponsImages[_weaponManager.SelectedWeaponIndex].SetEnabled(_player.Sandbox, true);
  83 |     }
```
- onchanged: `Assets/Arena Shooter/Scripts/Weapon/WeaponManager.cs:L153`

#### Writes

- write 1: `Assets/Arena Shooter/Scripts/Weapon/WeaponManager.cs:L79`
  - stack: `WeaponManager.NetworkFixedUpdate -> WeaponManager.SwitchToNextWeapon`

```text
  77 |         {
  78 |           int old             = SelectedWeaponIndex;
> 79 |           SelectedWeaponIndex = index;
  80 |           ChangeWeapons(old);
  81 |           break;
```

