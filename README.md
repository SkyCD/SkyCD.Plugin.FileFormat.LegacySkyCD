# Legacy SkyCD Formats

Open and save legacy SkyCD text and VB6 binary catalogs (`.scd`). Install **Legacy SkyCD Formats**
from SkyCD’s plugin marketplace. The plugin targets .NET 10 and uses the published SkyCD SDK.

The original Visual Basic implementation remains in Git history and historical releases.
This repository retains its [MIT license](LICENSE). The extracted SkyCD source is accompanied
by its [copyright and license notice](THIRD-PARTY-NOTICES.txt).

The tests that use the historical `gamez.scd` fixture expect a SkyCD checkout at `.host/SkyCD`.
Override that path with the `SkyCDHostRoot` MSBuild property for a local checkout.
