# Scripts / Costume
The main character's costume physics: bone-driven scarf simulation (`ScarfBoneResolver`, 60 Hz top-down solver with capsule/backstop anti-clipping and teleport reset) and the model turn that keeps it from whipping and leans it into the turns (`ModelTurnSmoother`). The robe's motion is baked into the clips. `ClothReset` remains only for legacy Unity Cloth references.
Owner: Dima / Mario. References only Core (`ITeleportListener`, called by the room door; `ILeanListener`, called by the player).
