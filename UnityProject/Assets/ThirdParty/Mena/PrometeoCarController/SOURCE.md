# PROMETEO: Car Controller

- Creator: Mena
- Product: PROMETEO: Car Controller
- Product page: https://mena-assets.com/product/prometeo-car-controller/
- Unity Asset Store package ID: 209444
- Local source: user-provided Unity package and FBX/documentation folder
- Source package SHA-256: `6bbceb60badf03d2bed4a8662e1bc74f20fe5f9b40a60f781ad8d74cb53b1482`
- Intake date: 2026-07-17

## Retained Content

- Original `PrometeoCarController.cs` and `PrometeoTouchInput.cs`
- Original 31-page controller documentation

The package's demo scenes, duplicate car, legacy UI, font, sound, smoke, skid,
and camera content are not retained. The project uses the AFRC car visual and a
project-owned WheelCollider integration based on Prometeo's documented physics
architecture.

The original controller reads Unity's legacy Input Manager directly. It is kept
as attributed reference source but is not attached to the player car because
this project uses the new Input System and enables vehicle controls only after
the player enters. The source header permits use and modification in personal
or commercial games and prohibits selling the script by itself.
