# Art / Characters / Player
Sarah_V2.fbx (the player model, by Miguel) + AnimCtrl_Sarah.controller + placeholder materials until art lands.

The controller is layered by weapon: the Base layer carries the unarmed clips and every weapon owns a layer (Scissors, Weapon2, Weapon3). The AnimID parameter picks the layer (0 = unarmed, 1 = scissors, ...), so the player code only has to set the weapon id. Sarah_Damaged_Mask.mask drives the additive Damage layer.

Rule: no clip may key the scarf, the Cloth moves it (Sarah_NoScarf.mask).

Old, no longer on the player: Sarah.fbx and its CharacterController.controller, Main_Char model + textures + materials, Scissors_Combined controller + Combined_scissors.anim.

Owner: Dima.
