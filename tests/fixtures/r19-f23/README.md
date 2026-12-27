# LanternPilot original component

This source, its three-state object graph and the two root actions are original NewKOF development data. Its courier and wing-lantern art comes from this project's `tools/R19F/art/LanternPilot.svg` and corresponding original RGBA atlas. The archive generator exports those authored poses into indexed PCX/SFF with an explicit 255-color palette and alpha threshold. That SFF is the authoritative source artwork for this component. Every loaded frame is decoded from the same generated SFF and DEF.

State 0 is intentionally absent in this original source. The domain declares the engine's native controlled standing terminal. The private reference archive retains its authored State 0 and cannot use this adapter to bypass that definition.

`python tools/R19F/component_acceptance.py --out <fresh directory>` creates the full original DEF archive, invokes the ordinary whole-character importer with resource decoding and validates the component graph. Generated archives, manifests, atlases and runtime evidence stay in the designated output directory. No private reference character or resources are included.
