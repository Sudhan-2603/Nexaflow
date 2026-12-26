# NexaFlow — Digital Twin Oil Pipeline & Tanker Monitoring System

> **Patent-Approved Invention Concept:** *"A Digital Twin-Based Intelligent Monitoring System for Early Detection and Prediction of Oil Pipeline Faults"*

An interactive **Unity 6.7 LTS (URP 17.7, DX12)** 3D Digital Twin simulating an offshore oil tanker (*PETRO TITAN*) and dual coastal petroleum terminals (**Refinery A — Load Dock** and **Port Depot B — Delivery Depot**), equipped with continuous manual valve controls, transparent cutaway fluid pipelines, multi-sensor IoT monitoring, real-time 3D fault/obstacle simulation, click-to-inspect frosted UI cards, and automated engineering process report generation.

---

## Key Features

- **3D Oil Tanker & Dual Oil Terminals**
  - Custom lofted **PETRO TITAN** oil tanker (`48 m` LOA) with bulbous bow, anchor windlasses, deck cargo piping rack, tank domes, amidships manifold, slewing hose crane, enclosed lifeboats, aft helipad, spinning propeller, steering rudder, rotating radar scanners, wake foam, and dynamic cargo draft (ship sinks as cargo fills to `12,000 BBL`).
  - Dual terminals (**Refinery A** & **Port Depot B**) fitted with **2K PBR riveted industrial oil storage tanks** (`Large_Oil_Storage_Tank.fbx`, 9 URP/Lit PBR material sets), concrete bund walls, pump houses, dolphins, rubber fenders, floodlight towers, articulated Chiksan marine loading arms, and **143 solid `BoxCollider`s** preventing vessel pass-through.
  - Stylized URP ocean water shader synchronized with C# wave buoyancy, organic coastal headland islands with pine trees, and 6 floating channel buoys.

- **Realistic Transparent Cutaway Fluid Pipelines (`[T]`)**
  - **46 monitored connecting pipe segments** seamlessly linking every storage tank wall flange (`RefTank_Crude_A`, `RefTank_Crude_B`, `RefTank_Fuel_C`) through flanged elbows, isolation valves, elevated trestles, articulated loading arms, and ship manifolds.
  - Custom `TransparentCutawayPipe.shader` renders distinct liquid physics per product:
    - **Crude Oil (Line A):** thick dark obsidian-brown viscous surging slugs with amber sheen
    - **Petrol (Line B):** bright translucent golden-straw shimmering stream with fine bubbles
    - **Marine Fuel / Diesel (Line C):** smooth cyan-blue laminar flow

- **12 Manually Controllable Isolation Gate Valves (`0%`–`100%`)**
  - **6 valves on Refinery A** (`V-101`–`V-106`) and **6 valves on Port Depot B** (`V-201`–`V-206`), selectable right inside the Digital Twin panel (`PORT A | PORT B` and `TANK 1-3 | SHIP 4-6` tabs) or by clicking any valve directly in 3D.
  - Multi-turn `720°` spoked handwheel rotation, rising threaded stem travel, analog PSI dial gauge, LED gradient (`RED` closed → `AMBER` throttled → `GREEN` open), and live upstream/downstream pressure & flow modulation.

- **Digital Twin AI Fault Detection & 3D Obstacles (`[F]`)**
  - Live telemetry: **Health Score (`0–100%`)**, **Risk Level**, **Remaining Useful Life (`RUL` days)**, **Pressure (`PSI`)**, **Flow (`BBL/hr`)**, **`ΔP` Drop**, **Temp (`°C`)**, and **Acoustic (`dB`)**.
  - 4 smart IoT edge sensor nodes (`PT-101`, `FT-102`, `AE-103`, `TT-104`) with pulsing Green/Amber/Red status LEDs clamped directly on the trestle pipes.
  - Interactive 3D fault & obstacle triggers:
    - **Internal Wax/Sludge Blockage Plug** (chokes Crude Line A inside the glass pipe)
    - **Pressurized Flange Oil Leak Spray** (physically stops when `V-101` is manually closed to `0%`)
    - **Pipe Corrosion & Pitting Collar** (reduces wall-thickness & predicted `RUL`)
    - **Dropped Cargo Impact Obstacle** (steel crate + hazard cones across trestle)
    - **Floating Harbor Obstacles** (debris raft, spill containment boom, maintenance float) with vessel proximity detection & collision stopping.

- **Click-to-Inspect Frosted Blur UI & Animated Text**
  - Short-click any ship, tank, valve, pipe, sensor, obstacle, jetty, or buoy to smoothly trigger a **URP Gaussian background blur** (`UIBlurController`), frosted glass info card with **slide-in/fade-in + typewriter text reveal + animated shimmer header**, live telemetry, and quick Valve/Pipe controls.

- **Automated Process Report Generator (`[DOC] REPORT [P]`)**
  - Top-bar button exports a timestamped **Engineering & Patent-Demo Process Report** in both `.txt` and `.md` formats under `Reports/` and displays it in a scrollable, blurred, animated modal with **Copy**, **Regenerate**, and **Open Reports** buttons.

---

## Controls

| Input | Action |
|---|---|
| `WASD` / Arrow Keys | Manually pilot *PETRO TITAN* (with solid obstacle collision stop) |
| `Space` | Emergency brake / stop vessel |
| `G` | Toggle Auto-Deliver loop (Refinery A ↔ Port Depot B) |
| `E` | Load or unload oil when docked in berth |
| `T` | Toggle Transparent Glass Cutaway Pipes (`ON` / `OFF`) |
| `F` | Toggle Digital Twin AI Fault & 12-Valve Control Panel |
| `P` | Generate & open full Process Report document (`.txt` & `.md`) |
| `Left Click` (short) | Click any 3D part to highlight & inspect details (with blur UI) |
| `Q` / `R` / `V` | Throttle selected valve `-10%`, `+10%`, or toggle Open/Shut |
| `1` – `5` | Camera presets (`Hero`, `Valves`, `Manifold`, `Chase`, `Harbor`) |
| `Drag` / `Scroll` | Orbit camera and zoom |
| `H` | Hide / show HUD for clean widescreen landscape view |

---

## Project Structure

```text
Assets/OilTankerDelivery/
├── Editor/
│   └── OilTerminalBuilder.cs        # Automated scene, PBR material, pipe, valve & collider builder
├── Models/                          # Ship, Terminal, Valve, Buoy, Cargo & LargeOilTank FBXs
├── Textures/                        # Hull, deck, tank signage, gauge & 2K PBR LargeOilTank maps
├── Materials/                       # URP/Lit PBR, ocean, flow & glass cutaway materials
├── Shaders/
│   ├── StylizedOceanWater.shader    # Synced multi-wave URP ocean + depth foam
│   ├── TransparentCutawayPipe.shader# Crude / Petrol / Marine Fuel glass cutaway flow shader
│   └── OilFlowPipe.shader           # Loading arm transfer flow indicator
├── Scripts/
│   ├── DigitalTwinMonitor.cs        # AI health, RUL, telemetry, 12-valve dual-port UI & faults
│   ├── PipelineValveController.cs   # Continuous 0–100% manual valve hydraulics & animation
│   ├── TransparentPipeController.cs # Glass cutaway liquid state controller
│   ├── OilTankerController.cs       # Ship propulsion, autopilot, wake & solid collision check
│   ├── OilCargoDeliveryManager.cs   # Load/unload cycle, loading arms, mooring lines & draft
│   ├── InspectablePart.cs           # Clickable part metadata & highlight feedback
│   ├── PartInspectorUI.cs           # Animated frosted-glass Part Inspector card
│   ├── ProcessReportGenerator.cs    # Automated .txt/.md report generator & modal viewer
│   ├── UIBlurController.cs          # Dedicated URP Gaussian blur overlay volume
│   ├── AnimatedTextHelper.cs        # Typewriter text & shimmer bar animation helpers
│   ├── ObstacleProximitySensor.cs   # Channel hazard radar for the vessel
│   ├── BuoyancyFloat.cs             # Wave-synced buoyancy & dynamic cargo draft
│   ├── WaterSurface.cs              # Shared wave math synced with ocean shader
│   ├── LoadingArmAnimator.cs        # Articulated marine loading arm coupling
│   ├── OrbitCameraController.cs     # Smooth orbit/zoom & 5 landscape camera presets
│   └── DeliveryHUD.cs               # Compact landscape HUD & top REPORT button
├── Prefabs/                         # Reusable ship & terminal prefabs
├── Settings/                        # URP HarborVolumeProfile (ACES, Bloom, Vignette, DoF)
└── Scenes/
    └── OilTankerDeliveryScene.unity # Main playable Digital Twin scene
```

---

## How to Run

1. Open this folder in **Unity 6.7 LTS (`6000.7.1f1`)** (Universal Render Pipeline, New Input System).
2. Open `Assets/OilTankerDelivery/Scenes/OilTankerDeliveryScene.unity` (or rebuild via **`Tools → Oil Tanker 3D → Build & Open Oil Tanker Scene`**).
3. Press **Play**.
   - Click **`2 VALVES`** to inspect the continuous flanged glass pipes, tanks, IoT sensors, and manual valves.
   - Switch between **`PORT A: REFINERY`** and **`PORT B: DEPOT`** to control all 12 valves manually (`0%–100%`).
   - Trigger **`BLOCKAGE PLUG`**, **`OIL LEAK FAULT`**, **`CORROSION RING`**, or **`DROP CRATE OBS`** to demonstrate early fault detection & predictive `RUL` alerts.
   - Click **`[DOC] REPORT [P]`** on the top bar to generate and export a full engineering report document to `Reports/`.

---

## Real-Time Industrial Applications

- **Offshore Tanker-to-Terminal Jetties:** Real-time monitoring of marine loading arm transfers and rapid valve shutoff to prevent ocean oil spills.
- **Refinery Tank-Farm Manifolds:** Continuous 0–100% valve telemetry, back-pressure protection, and cavitation risk prediction across crude/petrol/fuel lines.
- **Cross-Country Petroleum Trunklines:** Early detection of wax/sludge blockages, external third-party mechanical impacts, and chloride-induced wall-thinning corrosion.
- **Predictive Maintenance Scheduling:** Data-driven Remaining Useful Life (RUL) estimates guiding proactive valve, flange, and pipe replacement before catastrophic failure.

---

*Developed with Unity 6.7 LTS (URP 17.7) and Blender 5.3.1.*
