using BrilliantSkies.Blocks.Ai.WeaponControl;
using BrilliantSkies.Blocks.Ai.WeaponControl.Ciws;
using BrilliantSkies.Blocks.Ai.WeaponControl.Failsafe;
using BrilliantSkies.Blocks.Ai.Wireless;
using BrilliantSkies.Blocks.BreadBoards;
using BrilliantSkies.Blocks.Dancing;
using BrilliantSkies.Blocks.Decorative.Display;
using BrilliantSkies.Blocks.Gait;
using BrilliantSkies.Blocks.MissileBreadboard;
using BrilliantSkies.Blocks.SoundBlocks;
using BrilliantSkies.Blocks.Tutorials;
using BrilliantSkies.Common.Controls;
using BrilliantSkies.Common.Controls.AdvStimulii;
using BrilliantSkies.Constructs.Blocks.Sets.Unsorted.ModulesForPropulsionAndControl;
using BrilliantSkies.Ftd.Constructs.Modules.All.StandardExplosion;
using BrilliantSkies.Ftd.Missiles;
using BrilliantSkies.Ftd.Missiles.Ui;
using BrilliantSkies.ResourceGatherer;

namespace FtDSharp.CodeGen.Overrides;

/// <summary>MappingOverrides used to generate the SDK, in sections by area of interest.</summary>
internal static class FtdMappingOverrides
{
    public static MappingOverrides Build() => Summaries(Responders(Layout(References(Actions(Skips(MemberRenames(TypeRenames(new MappingOverrides()))))))));

    /// <summary>Block type names overridden to be more recognizable, derived from actual item names, and without internal/unneeded prefixes and suffixes.</summary>
    private static MappingOverrides TypeRenames(MappingOverrides c) => c
        // AI components and weapon controllers
        .Type<AIMainframe>(t => t.Rename("Mainframe"))
        .Type<AIFlagPost>(t => t.Rename("FlagPost"))
        .Type<AIFailsafe>(t => t.Rename("Failsafe"))
        .Type<AIAimPointSelection>(t => t.Rename("AimPointSelectionCard"))
        .Type<AITargetPrioritisationCard>(t => t.Rename("TargetPrioritisationCard"))
        .Type<AiBreadboard>(t => t.Rename("AIBreadboard"))
        .Type<AiWeaponControlBlock>(t => t.Rename("WeaponController"))
        .Type<AILocalWeaponControl>(t => t.Rename("LocalWeaponController"))
        .Type<AioLwcBlock>(t => t.Rename("AllInOneLocalWeaponController"))
        .Type<CiwsControllerBlock>(t => t.Rename("CiwsController"))
        .Type<AioCiwsControllerBlock>(t => t.Rename("AllInOneCiwsController"))
        .Type<AIWirelessReciever>(t => t.Rename("WirelessReceiver"))
        .Type<AIWirelessTransmitter>(t => t.Rename("WirelessTransmitter"))
        .Type<PIDGP>(t => t.Rename("GeneralPurposePID"))
        // Detection
        .Type<AiDetectionComponent>(t => t.Rename("Sensor"))
        .Type<AIRadar>(t => t.Rename("Radar"))
        .Type<AiRadar90>(t => t.Rename("Radar90"))
        .Type<AiPassiveRadar>(t => t.Rename("PassiveRadar"))
        .Type<AiRadarGimbal>(t => t.Rename("RadarTracker"))
        .Type<AiActiveSonar>(t => t.Rename("ActiveSonar"))
        .Type<AiActiveSonar90>(t => t.Rename("ActiveSonar90"))
        .Type<AiPassiveSonar>(t => t.Rename("PassiveSonar"))
        .Type<AiSonarTracker>(t => t.Rename("SonarTracker"))
        .Type<AiAcousticSensor>(t => t.Rename("AcousticSensor"))
        .Type<AiIrCamera>(t => t.Rename("IrCameraTracker"))
        .Type<AiIrCamera360>(t => t.Rename("IrCamera360"))
        .Type<AiIrCamera90>(t => t.Rename("IrCamera90"))
        .Type<VisibleCamera>(t => t.Rename("VisibleCameraTracker"))
        .Type<AIDetector>(t => t.Rename("RetroreflectionSensor"))
        .Type<AITracker>(t => t.Rename("LaserRangeFinder"))
        .Type<AiWirelessSnooper>(t => t.Rename("WirelessSnooper"))
        // Movement and structure. The Spinners and Turrets base classes don't have a placeable item so they
        // use a placeable derived class (spin blocks, turrets) instead, and the base's members move onto that class.
        .Type<Spinners>(t => t.Inline())
        .Type<PrecisionSpinBlock>(t => t.Rename("SpinBlock"))
        .Type<Turrets>(t => t.Inline())
        .Type<Turret360Precision>(t => t.Rename("Turret"))
        .Type<RiggingBlock>(t => t.Rename("Rigging"))
        .Type<ControlBlock>(t => t.Rename("Acb"))
        .Type<DriveWheel3m>(t => t.Rename("DriveWheel3M"))
        .Type<DriveWheel5m>(t => t.Rename("DriveWheel5M"))
        .Type<TurnWheel3m>(t => t.Rename("TurnWheel3M"))
        .Type<TurnWheel5m>(t => t.Rename("TurnWheel5M"))
        .Type<JetIntakePiped>(t => t.Rename("DuctedJetIntake"))
        .Type<JetIntakePipedFront>(t => t.Rename("FrontDuctedJetIntake"))
        .Type<JetIntakePipedSide>(t => t.Rename("SideDuctedJetIntake"))
        .Type<JetIntakePipedTop>(t => t.Rename("TopDuctedJetIntake"))
        .Type<SmallJetIntakePipedFront>(t => t.Rename("SmallFrontDuctedJetIntake"))
        .Type<EngineModelBlock>(t => t.Rename("FuelEngine"))
        .Type<FuelEngineTurboChargerBlock>(t => t.Rename("TurboCharger"))
        .Type<FuelEngineTurboChargerBlockInline>(t => t.Rename("InlineTurboCharger"))
        // Weapons and related
        .Type<LaserMultipurpose>(t => t.Rename("MultipurposeLaser"))
        .Type<MissileControl>(t => t.Rename("MissileController"))
        .Type<MissileBlockLaser>(t => t.Rename("MissileLaserDesignator"))
        .Type<MissileBlockStaggeredFire>(t => t.Rename("StaggeredFireAddOn"))
        .Type<MissileBreadboardBlock>(t => t.Rename("MissileBreadboard"))
        .Type<AdvCannonVenting>(t => t.Rename("ApsCooler"))
        .Type<AdvCannonCorner>(t => t.Rename("ApsCoolerCorner"))
        .Type<AdvCannonSplitter>(t => t.Rename("ApsThreeWayCooler"))
        .Type<AdvCannon4way>(t => t.Rename("ApsFourWayCooler"))
        .Type<AdvCannon5way>(t => t.Rename("ApsFiveWayCooler"))
        .Type<AdvCannonAmmoIntake>(t => t.Rename("ApsAmmoIntake"))
        .Type<AdvCannonAutoloader>(t => t.Rename("ApsAutoloader"))
        .Type<AdvCannonBarrel>(t => t.Rename("ApsBarrel"))
        .Type<AdvCannonBeltFeedAutoloader>(t => t.Rename("BeltFedAutoloader"))
        .Type<AdvCannonFiringPiece>(t => t.Rename("ApsFiringPiece"))
        .Type<AdvCannonAmmoClip>(t => t.Rename("ApsAmmoClip"))
        .Type<AdvCannonRailBarrel>(t => t.Rename("ApsRailBarrel"))
        .Type<AdvCannonLaserTargeter>(t => t.Rename("ApsLaserTargeter"))
        .Type<AdvAmmoController>(t => t.Rename("ApsAmmoController"))
        .Type<AdvAmmoCustomiser>(t => t.Rename("ApsAmmoCustomiser"))
        .Type<AdvAmmoEjector>(t => t.Rename("ApsAmmoEjector"))
        .Type<AdvAmmoEjectorBack>(t => t.Rename("ApsRearAmmoEjector"))
        .Type<AdvCannonConnector>(t => t.Rename("Aps6WayConnector"))
        .Type<AdvCannonRailgunAttachPoint>(t => t.Rename("ApsRailAttachmentPoint"))
        .Type<AdvCannonRailgunCharger>(t => t.Rename("ApsRailCharger"))
        .Type<AdvCannonGaugeIncrease>(t => t.Rename("ApsGaugeIncreaser"))
        .Type<CannonAutoLoader>(t => t.Rename("CramAutoLoader"))
        .Type<CannonAutoLoaderManualPlacement>(t => t.Rename("CramManualAutoLoader"))
        .Type<CannonBarrel>(t => t.Rename("CramBarrel"))
        .Type<CannonBarrelCommon>(t => t.Rename("CramBarrelCommon"))
        .Type<CannonFiringPiece>(t => t.Rename("CramFiringPiece"))
        .Type<CannonFusingBox>(t => t.Rename("CramFusingBox"))
        .Type<CannonLaserTargetter>(t => t.Rename("CramLaserTargeter"))
        .Type<CannonPivotBarrel>(t => t.Rename("CramPivotBarrel"))
        .Type<CannonRecoilReducer>(t => t.Rename("CramMuzzleBrake"))
        .Type<CannonSuppresor>(t => t.Rename("CramSuppressor"))
        .Type<CannonConnector>(t => t.Rename("Cram6WayConnector"))
        .Type<CannonEmpWarhead>(t => t.Rename("CramEmpPellets"))
        .Type<CannonFragWarhead>(t => t.Rename("CramFragPellets"))
        .Type<CannonArmourPiercingWarhead>(t => t.Rename("CramHardenerPellets"))
        .Type<CannonExplosiveWarhead>(t => t.Rename("CramHEPellets"))
        .Type<CannonIncendiaryWarhead>(t => t.Rename("CramIncendiaryPellets"))
        .Type<CannonPredictor>(t => t.Rename("CramPredictor"))
        .Type<BombChuteBarrel>(t => t.Rename("CramBombChute"))
        .Type<CannonGaugeIncrease>(t => t.Rename("CramGaugeIncreaser"))
        .Type<FlamerCompressorLarge>(t => t.Rename("LargeFlamerCompressor"))
        .Type<FlamerTankLarge>(t => t.Rename("LargeFlamerTank"))
        .Type<ParticleCannonPipe>(t => t.Rename("PacTube"))
        .Type<ParticleCannonPipeCorner>(t => t.Rename("PacTubeCorner"))
        .Type<ParticleCannonPipeEnd>(t => t.Rename("PacTubeEnd"))
        .Type<ParticleCannonCloseRange>(t => t.Rename("ShortRangePacLens"))
        .Type<ParticleCannonMeleeLens>(t => t.Rename("MeleePacLens"))
        .Type<ParticleCannonScatter>(t => t.Rename("ScatterPacLens"))
        .Type<ParticleCannonSniperAsymmetric>(t => t.Rename("LongRangeAsymmetricPacLens"))
        .Type<ParticleCannonSniperAsymmetricMirror>(t => t.Rename("LongRangeAsymmetricMirrorPacLens"))
        .Type<ParticleCannonSniperRearInputs>(t => t.Rename("LongRangeRearInputPacLens"))
        .Type<ParticleCannonSniperSymmetric>(t => t.Rename("LongRangeSymmetricPacLens"))
        .Type<ParticleCannonVertical>(t => t.Rename("VerticalPacLens"))
        .Type<CiwsJammerBlock>(t => t.Rename("DirectionalEcmJammer"))
        // Other blocks
        .Type<SoundBlock>(t => t.Rename("SoundEmitter"))
        .Type<TextBlock>(t => t.Rename("TextDisplay"))
        .Type<VideoBlock>(t => t.Rename("VideoScreen"));

    /// <summary>Member names that are misleading, internal, or would collide.</summary>
    private static MappingOverrides MemberRenames(MappingOverrides c) => c
        .Type<ShieldProjector>(t => t
            .Package(nameof(ShieldProjector.ShieldData), p => p.Var(nameof(ShieldData.ExcessDrive), m => m.Rename("Strength"))))
        .Type<TractorBeam>(t => t
            .Package(nameof(TractorBeam.Data), p => p
                .Var(nameof(TractorBeamData.Mode), m => m.Rename("Enabled"))
                .Var(nameof(TractorBeamData.Target), m => m.Summary("Force that the beam targets, or null for none."))))
        .Type<SubvehicleSpawner>(t => t
            .Package(nameof(SubvehicleSpawner.Positioning), p => p
                .Var(nameof(DronePositioning.ForceId), m => m.Rename("Drone").Summary("Drone latched to the spawner, or null for none."))))
        .Type<EngineModelBlock>(t => t
            // A fuel engine both makes power and draws it; the two priorities are different settings.
            .Package(nameof(EngineModelBlock.PriorityData), p => p.Var(nameof(PowerCreatorData.Priority), m => m.Rename("PowerPriority")))
            .Package(nameof(EngineModelBlock.UserPriorityData), p => p.Var(nameof(PowerUserData.Priority), m => m.Rename("PowerUsagePriority"))))
        .Type<ConstructableWeapon>(t => t
            .Readable(nameof(ConstructableWeapon.SpeedReader), m => m.Rename("ProjectileSpeed"))
            .Readable(nameof(ConstructableWeapon.HasFiredReader), m => m.Rename("ShotsFiredSinceLastCheck"))
            .Package(nameof(ConstructableWeapon.FiringArc), p => p
                .Var(nameof(WeaponFiringArc.MinPlatformAz), m => m.Rename("MinimumAzimuth"))
                .Var(nameof(WeaponFiringArc.MaxPlatformAz), m => m.Rename("MaximumAzimuth"))
                .Var(nameof(WeaponFiringArc.MinPlatformEl), m => m.Rename("MinimumElevation"))
                .Var(nameof(WeaponFiringArc.MaxPlatformEl), m => m.Rename("MaximumElevation"))
                .Var(nameof(WeaponFiringArc.FlipAz), m => m.Rename("FlipAzimuth")))
            .Package(nameof(ConstructableWeapon.WeaponData), p => p
                .Var(nameof(WeaponData.SavedReloadTime), m => m.Rename("ReloadTime"))))
        // APS and CRAM members repeat the weapon's name and/or don't accurately describe their purpose.
        .Type<AdvCannonFiringPiece>(t => t
            .Readable(nameof(AdvCannonFiringPiece.direction), m => m.Rename("BarrelAimDirection"))
            .Readable(nameof(AdvCannonFiringPiece.lerpDirection), m => m.Rename("BarrelCurrentDirection"))
            .Readable(nameof(AdvCannonFiringPiece.APSLoaded), m => m.Rename("IsLoaded"))
            .Readable(nameof(AdvCannonFiringPiece.APSBarrelLoaded), m => m.Rename("IsBarrelReady"))
            .Readable(nameof(AdvCannonFiringPiece.APSHydraulicCapacity), m => m.Rename("RecoilAbsorptionCapacity"))
            .Readable(nameof(AdvCannonFiringPiece.APSInaccuracy), m => m.Rename("Inaccuracy"))
            .Readable(nameof(AdvCannonFiringPiece.APSShellDiameter), m => m.Rename("ShellDiameter"))
            .Package(nameof(AdvCannonFiringPiece.Data), p => p
                .Var(nameof(AdvCannonData.DontFireBelow), m => m.Rename("DontFireBelowEnergyFraction"))
                .Var(nameof(AdvCannonData.UntouchableReserve), m => m.Rename("UntouchableEnergyFraction"))
                .Var(nameof(AdvCannonData.FractionForAccuracy), m => m.Rename("EnergyFractionForAccuracy"))
                .Var(nameof(AdvCannonData.EnergyToUse), m => m.Rename("MaxEnergyPerShot"))))
        .Type<CannonFiringPiece>(t => t
            .Readable(nameof(CannonFiringPiece.direction), m => m.Rename("BarrelAimDirection"))
            .Readable(nameof(CannonFiringPiece.lerpDirection), m => m.Rename("BarrelCurrentDirection"))
            .Readable(nameof(CannonFiringPiece.CRAMBombChute), m => m.Rename("HasBombChute"))
            .Readable(nameof(CannonFiringPiece.CRAMEmpPerSec), m => m.Rename("EmpPelletsPerSecond"))
            .Readable(nameof(CannonFiringPiece.CRAMExpPerSec), m => m.Rename("ExplosivePelletsPerSecond"))
            .Readable(nameof(CannonFiringPiece.CRAMFragPerSec), m => m.Rename("FragPelletsPerSecond"))
            .Readable(nameof(CannonFiringPiece.CRAMHardPerSec), m => m.Rename("HardenerPelletsPerSecond"))
            .Readable(nameof(CannonFiringPiece.CRAMTotalPellets), m => m.Rename("TotalPellets"))
            .Readable(nameof(CannonFiringPiece.CRAMdiameter), m => m.Rename("ShellDiameter"))
            .Readable(nameof(CannonFiringPiece.CRAMreload), m => m.Rename("CurrentReloadTime"))
            .Package(nameof(CannonFiringPiece.CramData), p => p
                .Var(nameof(CramData.ClusterAlignment), m => m.IntoNestedClass("Cluster", "Alignment"))
                .Var(nameof(CramData.ClusterBomblets), m => m.IntoNestedClass("Cluster", "Bomblets"))
                .Var(nameof(CramData.ClusterLength), m => m.IntoNestedClass("Cluster", "Length"))
                .Var(nameof(CramData.ClusterReleaseInterval), m => m.IntoNestedClass("Cluster", "ReleaseInterval"))
                .Var(nameof(CramData.ClusterRotation), m => m.IntoNestedClass("Cluster", "Rotation"))
                .Var(nameof(CramData.ClusterShape), m => m.IntoNestedClass("Cluster", "Shape"))
                .Var(nameof(CramData.ClusterSpeedVariation), m => m.IntoNestedClass("Cluster", "SpeedVariation"))
                .Var(nameof(CramData.ClusterWidth), m => m.IntoNestedClass("Cluster", "Width"))
                .Var(nameof(CramData.Shotgun), m => m.IntoNestedClass("Shotgun", "Enabled"))
                .Var(nameof(CramData.ShotgunHorizontalSpread), m => m.IntoNestedClass("Shotgun", "HorizontalSpread"))
                .Var(nameof(CramData.ShotgunProjectiles), m => m.IntoNestedClass("Shotgun", "Projectiles"))
                .Var(nameof(CramData.ShotgunShape), m => m.IntoNestedClass("Shotgun", "Shape"))
                .Var(nameof(CramData.ShotgunSpeedVariation), m => m.IntoNestedClass("Shotgun", "SpeedVariation"))
                .Var(nameof(CramData.ShotgunVerticalSpread), m => m.IntoNestedClass("Shotgun", "VerticalSpread"))))
        .Type<AdvCannonLaserTargeter>(t => t.Readable(nameof(AdvCannonLaserTargeter.LaserTFuseTime), m => m.Rename("FuseTime")))
        // Current values that need to be differentiated from the controlling property (ActualAzimuth beside Azimuth).
        .Type<TelescopicPiston>(t => t.Readable(nameof(TelescopicPiston.ExtensionReader), m => m.Rename("CurrentExtension")))
        .Type<PrecisionSpinBlock>(t => t.Readable(nameof(PrecisionSpinBlock.AzimuthReader), m => m.Rename("ActualAzimuth")))
        .Type<BallJoint>(t => t
            .Readable(nameof(BallJoint.TiltReader), m => m.Rename("ActualTilt"))
            .Readable(nameof(BallJoint.RollReader), m => m.Rename("ActualRoll")))
        .Type<BallTurret>(t => t.Readable(nameof(BallTurret.RollReader), m => m.Rename("CurrentRoll")))
        .Enum<BeltFeedShellRackModel.eState>("BeltFeedShellRackState")
        .EnumLikeClass<MissileSize>(["Small", "Medium", "Large", "Huge"]);

    private static MappingOverrides Skips(MappingOverrides c) => c
        .Type<AprilFirst>(t => t.Skip())
        .Type<AiCardDepreciated>(t => t.Skip())
        // Placable CIWS controller is identical to its parent class and gets inherited by the all in one variant, so use CiwsController as the base class.
        .Type<AntiMissileCannonController>(t => t.Merge())
        // Shell rack state, shared by autoloaders and firing pieces. The game keeps the belt timing for itself. The loaded
        // shell is currently just an id - generating references to the actual shell aren't implemented yet, but once they are it will become a reference to the shell.
        .PackageType<ShellRackData>(p => p
            .Var(nameof(ShellRackData.BeltWasFiring), m => m.Skip())
            .Var(nameof(ShellRackData.BeltSecondsSinceFired), m => m.Skip())
            .Var(nameof(ShellRackData.LoadedShellId), m => m.Skip()))
        // Source of the intake's assigned shell: 0 -> this construct's ammo controller, 1 -> the main construct's, above 1 -> saved shell design.
        // After generating references is implemented this will become a typed assigned shell.
        .Type<AdvCannonAmmoIntake>(t => t.Package(nameof(AdvCannonAmmoIntake.Info), p => p.Var(nameof(ConnectionInfo.ConnectionLevel), m => m.Skip())))
        // The game sets ShotgunBarrelSeen once, to switch on the shotgun of a design that had a shotgun barrel.
        .Type<CannonFiringPiece>(t => t.Package(nameof(CannonFiringPiece.CramData), p => p
            .Var(nameof(CramData.ShotgunBarrelSeen), m => m.Skip())))
        // The game names this readable "obsolete" without marking it [Obsolete].
        .Type<ConstructableWeapon>(t => t.Readable("obsolete", m => m.Skip()))
        // Duplicate properties (SDK already has something to get the value from).
        .Type<TextBlock>(t => t
            .Readable(nameof(TextBlock.Text0Reader), m => m.Skip())
            .Readable(nameof(TextBlock.Text1Reader), m => m.Skip())
            .Readable(nameof(TextBlock.Text2Reader), m => m.Skip()))
        .Type<SignPost>(t => t.Readable(nameof(SignPost.TextReader), m => m.Skip()))
        .Type<AiWeaponControlBlock>(t => t.Readable(nameof(AiWeaponControlBlock.Priority), m => m.Skip()))
        // Hides BlockWithPropulsion.RampValueReader with its own calculation. The generator dispatching on the
        // block's runtime type isn't implemented yet, so it uses the base class's value instead.
        .Type<PropellerHub>(t => t.Readable(nameof(PropellerHub.RampValueReader), m => m.Skip()));

    /// <summary>Event triggers that fire when written to turned into intuitively named methods.</summary>
    private static MappingOverrides Actions(MappingOverrides c) => c
        .Type<ConstructableWeapon>(t => t.Package(nameof(ConstructableWeapon.WeaponData), p => p
            .Var(nameof(WeaponData.FireNow), m => m.AsAction("Fire", "Issues the weapon's fire command."))))
        .Type<AdvCannonFiringPiece>(t => t.Package(nameof(AdvCannonFiringPiece.Data), p => p
            .Var(nameof(AdvCannonData.ClearAllClips), m => m.AsAction("ClearAllClips", "Empties the cannon's ammo clips."))))
        .Type<AdvAmmoEjector>(t => t.Package(nameof(AdvAmmoEjector.Data), p => p
            .Var(nameof(AdvAmmoEjectorData.EjectNow), m => m.AsAction("Eject", "Ejects the ammo now."))))
        .Type<BrilliantSkies.Blocks.Separator.Separator>(t => t.Package("Data", p => p
            .Var(nameof(BrilliantSkies.Blocks.Separator.SeparatorData.TriggerSeparationNow), m => m.AsAction("Separate", "Separates now, if possible."))
            .Var(nameof(BrilliantSkies.Blocks.Separator.SeparatorData.TriggerReattachmentNow), m => m.AsAction("Reattach", "Reattaches now, if possible."))))
        .Type<SmokeDispenser>(t => t.Package(nameof(SmokeDispenser.Data), p => p
            .Var(nameof(SmokeDispenserData.DeployNow), m => m.AsAction("Deploy", "Deploys smoke now."))))
        .Type<BrilliantSkies.Blocks.BlueprintSpawner.Spawner>(t => t.Package("Data", p => p
            .Var(nameof(BrilliantSkies.Blocks.BlueprintSpawner.SpawnerData.SpawnTrigger), m => m.AsAction("Spawn", "Spawns the default vehicle."))
            .Var(nameof(BrilliantSkies.Blocks.BlueprintSpawner.SpawnerData.HeldForce), m => m.Summary("Vehicle that the spawner last spawned, or null for none."))))
        .Type<ControlBlock>(t => t.Package("Data", p => p
            .Var("TriggerATestNow", m => m.AsAction("Test", "Activates the block now, as its test button does."))));

    /// <summary>Settings that hold the id of another block, turned into the block itself.</summary>
    private static MappingOverrides References(MappingOverrides c) => c
        .Type<ParticleCannonMeleeLens>(t => t.Package(nameof(ParticleCannonMeleeLens.Data), p => p
            .Var(nameof(MeleeLensData.TargetMeleeLensId), m => m
                .AsBlockReference<ParticleCannonMeleeLens>(none: -1)
                .Rename("ConnectedLens")
                .Summary("Melee lens on the same construct that the beam connects to, or null for none. " +
                    "Setting to null after the connection has been established does effectively nothing, keeping the old beam drawn and doing damage to keep consistent with vanilla behavior."))));

    /// <summary>Packages that are repeated, or just read better as a group.</summary>
    private static MappingOverrides Layout(MappingOverrides c) => c
        // Twelve game types that differ only in tube geometry and these three values.
        .Type<LaunchpadAbstract>(t => t.Collapse().Rename("Launcher")
            .Expose(nameof(LaunchpadAbstract.Size), "Size of missile the pad launches.")
            .Expose(nameof(LaunchpadAbstract.IsLight), "Whether the pad is a rail launcher rather than a heavy one.")
            .Expose(nameof(LaunchpadAbstract.IsInverted), "Whether the pad launches to the rear.")
            .Package(nameof(LaunchpadAbstract.parameters), p => p
                .Var(nameof(UIParameterBag.P0), m => m.Rename("WarheadArmDelay"))
                .Var(nameof(UIParameterBag.P1), m => m.Rename("GuidanceDelay"))
                .Var(nameof(UIParameterBag.P2), m => m.Rename("EjectionElevation"))
                .Var(nameof(UIParameterBag.P3), m => m.Rename("EjectionAzimuth"))
                .Var(nameof(UIParameterBag.P4), m => m.Rename("FreeSpaceUsage"))
                .Var(nameof(UIParameterBag.P5), m => m.Rename("ThrustBeforeLock"))
                .Var(nameof(UIParameterBag.P6), m => m.Rename("RailEject"))
                .Var(nameof(UIParameterBag.P7), m => m.Rename("DefaultGuidance"))
                .Var(nameof(UIParameterBag.P8), m => m.Rename("BreadboardControllerId"))))
        // Size and side-count variants of two collectors.
        .Type<PlasmaCollector>(t => t.Collapse())
        // Propulsion blocks only support some effects, so extract that info from flags so the SDK class only gets the supported effects.
        .Type<CommonPropulsionBlock>(t => t.Package(nameof(CommonPropulsionBlock.EffectToggle), p => p
            .PushDown(PushDownTo.Concrete)
            .Var(nameof(EffectToggle.AllowEffects), m => m.OnlyWhere("DisplayEffectToggle"))
            .Var(nameof(EffectToggle.DisplayFlame), m => m.OnlyWhere("DisplayEffectToggle", "SupportFlame"))
            .Var(nameof(EffectToggle.DisplayLight), m => m.OnlyWhere("DisplayEffectToggle", "SupportLight"))
            .Var(nameof(EffectToggle.DisplaySmoke), m => m.OnlyWhere("DisplayEffectToggle", "SupportSmoke"))
            .Var(nameof(EffectToggle.DisplayTrail), m => m.OnlyWhere("DisplayEffectToggle", "SupportTrail"))
            .Var(nameof(EffectToggle.DisplayBubbles), m => m.OnlyWhere("DisplayEffectToggle", "SupportBubbles"))
            .Var(nameof(EffectToggle.DisplayWake), m => m.OnlyWhere("DisplayEffectToggle", "SupportWake"))
            .Var(nameof(EffectToggle.YawAngle), m => m.OnlyWhere("SupportsYawPitchAngle"))
            .Var(nameof(EffectToggle.PitchAngle), m => m.OnlyWhere("SupportsYawPitchAngle"))
            .Var(nameof(EffectToggle.PointingMethod), m => m.OnlyWhere("SupportsYawPitchAngle"))))
        .Type<SteamCrankPiston>(t => t
            .Package(nameof(SteamCrankPiston.InputStorageData), p => p.SharedClass("SteamStorage", "Input"))
            .Package(nameof(SteamCrankPiston.OutputStorageData), p => p.SharedClass("SteamStorage", "Output")))
        .Type<CiwsControllerBlock>(t => t
            .Package(nameof(CiwsControllerBlock.MainRuleSet), p => p.SharedClass("TargetRules", "MainRules"))
            .Package(nameof(CiwsControllerBlock.LockedRuleSet), p => p.SharedClass("TargetRules", "LockedRules")))
        .Type<VideoBlock>(t => t.List("Channels", "VideoScreenChannel", ["Channel1", "Channel2", "Channel3", "Channel4", "Channel5", "Channel6", "Channel7", "Channel8"]))
        .Type<DisplayPanel>(t => t.List("Gauges", "Gauge", ["Data1", "Data2", "Data3"]))
        .Type<AdvAmmoCustomiser>(t => t.List("ModuleParameters", "ShellModuleParameters",
            ["FirstModuleParams", "SecondModuleParams", "ThirdModuleParams", "FourthModuleParams"]))
        .Type<Podium>(t => t
            .Package(nameof(Podium.IkLeftHand), p => p.SharedClass("IkLimb", "Ik", "LeftHand"))
            .Package(nameof(Podium.IkRightHand), p => p.SharedClass("IkLimb", "Ik", "RightHand"))
            .Package(nameof(Podium.IkLeftFoot), p => p.SharedClass("IkLimb", "Ik", "LeftFoot"))
            .Package(nameof(Podium.IkRightFoot), p => p.SharedClass("IkLimb", "Ik", "RightFoot"))
            .List("LimbLinks", "LimbLink", ["LimbLink1", "LimbLink2", "LimbLink3", "LimbLink4", "LimbLink5", "LimbLink6"]))
        .Type<ControlBlock>(t => t
            .Package(nameof(ControlBlock.TheConditionConfiguration), p => p.SharedClass("AcbCondition", "Condition"))
            .Package(nameof(ControlBlock.TheActionConfiguration), p => p.SharedClass("AcbAction", "Action")));

    /// <summary>
    /// Responder properties: each property holds the requested value a block is driven to and settings for how it responds to propulsion requests. The value
    /// gets lifted onto the block under what it controls, and the settings go in the block's <c>PropulsionResponse</c> under
    /// the same name. Complex controller inputs (which also move the value) get a shared class beside it.
    /// </summary>
    private static MappingOverrides Responders(MappingOverrides c) => c
        .PackageType<AdvRespondingModuleVariableGoverner>(p => p
            .Alias(ResponderName)
            .SharedClass("ResponseSettings", name => ["PropulsionResponse", name])
            .Var(nameof(AdvRespondingModuleVariableGoverner.GovernedValue), m => m.Lift(name => name, GovernedSummary)))
        .PackageType<StandardPropulsionModule>(p => p
            .Alias(ResponderName)
            .SharedClass("ResponseSettings", name => ["PropulsionResponse", name])
            .Var(nameof(StandardPropulsionModule.GovernedValue), m => m.Lift(name => name, GovernedSummary))
            .Var(nameof(StandardPropulsionModule.AutomaticControlType), m => m.Lift("AutomaticControl")))
        .PackageType<AdvStimuliiModule>(p => p
            .Alias(property => Strip(property, "Control"))
            .SharedClass("ControllerInputs", name => [name + "ControllerInputs"])
            .Var(nameof(AdvStimuliiModule.ps1), m => m.Rename("Increase1"))
            .Var(nameof(AdvStimuliiModule.ps2), m => m.Rename("Increase2"))
            .Var(nameof(AdvStimuliiModule.ps3), m => m.Rename("Increase3"))
            .Var(nameof(AdvStimuliiModule.ns1), m => m.Rename("Decrease1"))
            .Var(nameof(AdvStimuliiModule.ns2), m => m.Rename("Decrease2"))
            .Var(nameof(AdvStimuliiModule.ns3), m => m.Rename("Decrease3")))
        .PackageType<GaitFollower>(p => p
            .Alias(property => Strip(property, "Gait"))
            .SharedClass("GaitAxis", name => ["Gait", name]))
        // One responder controls something different on each of these block types, so each names its own.
        .Type<BlockWithControlAndGovernedVariable>(t => t.Package(nameof(BlockWithControlAndGovernedVariable.Responder), p => p.PushDown()))
        .Type<AirRudder>(t => t.Package("Responder", p => p.Named("Deflection", "Rudder setting, from -1 (turn left) to 1 (turn right).")))
        .Type<AirElevator>(t => t.Package("Responder", p => p.Named("Deflection", "Elevator setting, from -1 (down force) to 1 (up force).")))
        .Type<Aileron>(t => t.Package("Responder", p => p.Named("Deflection", "Aileron setting, from -1 (down force) to 1 (up force).")))
        .Type<UniversalFlightSurface>(t => t.Package("Responder", p => p.Named("Deflection", "Surface setting, from -1 (down force) to 1 (up force).")))
        .Type<ControlSurfacePivot>(t => t.Package("Responder", p => p.Named("Deflection", "Control surface setting, from -1 (down force) to 1 (up force).")))
        .Type<Rudder>(t => t.Package("Responder", p => p.Named("Deflection", "Rudder angle, from -1 (turn left) to 1 (turn right).")))
        .Type<Hydrofoil>(t => t.Package("Responder", p => p.Named("Angle", "Hydrofoil angle, from -45 degrees (down force) to 45 (up force).")))
        .Type<BalloonDeployer>(t => t.Package("Responder", p => p.Named("Deployment", "Balloon size and lift, from 0 (no balloon) to 1 (full balloon).")))
        .Type<AirPump>(t => t.Package("Responder", p => p.Named("Strength", "Pump strength, from 0 (off) to 1 (full potential).")))
        .Type<ElectricEngine>(t => t.Package("Responder", p => p.Named("PowerOutput", "Output limit, as a fraction of the most the engine can make from its batteries.")))
        .Type<SailCore>(t => t.Package("Responder", p => p.Named("WinchPosition", "Winch position, from 0 (no sail area) to 1 (full sail area).")))
        .Type<SailWinch>(t => t.Package(nameof(SailWinch.Responder), p => p.Named("WinchPosition", "Winch position, from 0 (no sail area) to 1 (full sail area).")))
        .Type<TelescopicPiston>(t => t.Package("Responder", p => p.Named("Extension", "Extension, in metres.")))
        .Type<SteamCrankMotor>(t => t.Package("Responder", p => p.Named("RotationRequest", "Rotation requested of the drills on the block's crank, from -1 to 1.")))
        .Type<SteamCrankTransmission>(t => t.Package("Responder", p => p.Named("RotationRequest", "Rotation requested of the drills on the block's crank, from -1 to 1.")))
        .Type<DecorationPivot>(t => t.Package("Responder", p => p.Named("RestingInput", "Input when nothing else is driving it, from -1 to 1. At 1 the decorations move and turn as far as the pivot's settings say, and at -1 the other way.")))
        // A warp is an action, not a value to hold: a hand-written method replaces the setting.
        .Type<WarpDriveController>(t => t.Package("Responder", p => p
            .Named("Warp")
            .Var(nameof(AdvRespondingModuleVariableGoverner.GovernedValue), m => m.HandWritten())));

    private static string GovernedSummary(string name) =>
        $"Setting that propulsion requests add to or replace, as PropulsionResponse.{name} says.";

    /// <summary>
    /// Name for what a responder controls: <c>TiltControl</c> -> <c>Tilt</c>, <c>ResponderYaw</c> -> <c>Yaw</c>. 
    /// A propulsion module controls the resting drive.<br/>
    /// <c>Responder</c>s by themselves don't have a name, so the block type's override has to name it.
    /// </summary>
    private static string? ResponderName(string property) => property switch
    {
        "Propulsion" => "RestingDrive",
        "Responder" => null,
        _ => Strip(property, "Control", "Responder", "Response", "Governer"),
    };

    private static string Strip(string name, params string[] words)
    {
        foreach (var word in words)
        {
            if (name.Length > word.Length && name.EndsWith(word, StringComparison.Ordinal)) return name[..^word.Length];
            if (name.Length > word.Length && name.StartsWith(word, StringComparison.Ordinal)) return name[word.Length..];
        }
        return name == words.FirstOrDefault() ? "" : name;
    }

    private static MappingOverrides Summaries(MappingOverrides c) => c
        .Summary("PropulsionResponse", "How the block's values answer propulsion requests, one ResponseSettings for each.")
        .Summary("ResponseSettings", "How propulsion requests move one value: a scale and a response type for each axis.")
        .Summary("ControllerInputs", "Complex controller inputs that move a value: up to three raise it and three lower it.")
        .Summary("Gait", "How the block's axes follow a walking gait, one GaitAxis for each.")
        .Summary("GaitAxis", "How one axis follows a walking gait.")
        .Summary("SteamStorage", "Steam on one side of a piston.")
        .Summary("Cluster", "How a cluster shell spreads its bomblets.")
        .Summary("Shotgun", "Whether the cannon fires each shell as a spread of smaller projectiles, and how they spread.")
        .Summary("TargetRules", "Rules that a CIWS controller uses to rate incoming munitions.")
        .Summary("VideoScreenChannel", "One channel of a video screen.")
        .Summary("Gauge", "One gauge of a display.")
        .Summary("ShellModuleParameters", "Settings of one module of the shell an ammo customiser makes.")
        .Summary("Ik", "Inverse kinematics targets for an animation block's hands and feet.")
        .Summary("IkLimb", "Inverse kinematics target for one hand or foot.")
        .Summary("LimbLink", "One limb link of an animation block.")
        .Summary("AcbCondition", "Condition an automated control block checks.")
        .Summary("AcbAction", "Action an automated control block takes when its condition holds.")
        .Summary("MissileSize", "Size of a missile, and of the launcher that fires it.");
}
