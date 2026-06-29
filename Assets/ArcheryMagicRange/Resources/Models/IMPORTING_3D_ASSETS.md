# Importing 3D Assets

Put `.fbx`, `.obj`, or `.glb` files under `Assets/ArcheryMagicRange/Resources/Models` to make them loadable with `Resources.Load<GameObject>("Models/AssetName")`.

For this project, `FallingEnemyCrate.obj` is already imported and used by the Falling Box level enemies. To replace it, drop a model file in the same folder, wait for Unity to import it, then update `FallingEnemyAssetResourcePath` in `MagicRangeGame.cs` to the model name without the extension.

After importing, add or verify a collider on the spawned root object. `MagicRangeGame` adds a trigger `BoxCollider` automatically when the imported model does not provide one.