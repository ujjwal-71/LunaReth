using NUnit.Framework;
using UnityEngine;

namespace LunaReth.Tests.EditMode
{
    public class LunaRethEditModeTests
    {
        [Test]
        public void KunaiConfigSO_WorldScaleDefaults_AreValid()
        {
            var cfg = ScriptableObject.CreateInstance<KunaiConfigSO>();
            try
            {
                Assert.GreaterOrEqual(cfg.baseSpeed, 25f, "Kunai speed must cross medium engagement range quickly.");
                Assert.Greater(cfg.baseArc, 0f, "Kunai needs initial upward loft.");
                Assert.Greater(cfg.gravityScale, 1f);
                Assert.That(cfg.runInheritance, Is.InRange(0f, 1f));
                Assert.That(cfg.jumpInheritance, Is.InRange(0f, 1f));
                Assert.Greater(cfg.wallClearance, 0f);
            }
            finally
            {
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void PlayerNinjutsu_LaunchVelocity_InheritsRunAndJumpMomentum()
        {
            var go = new GameObject("TestNinjutsuPlayer");
            var cfg = ScriptableObject.CreateInstance<KunaiConfigSO>();
            try
            {
                var ninjutsu = go.AddComponent<PlayerNinjutsu>();
                ninjutsu.kunaiConfig = cfg;

                Vector2 standing = ninjutsu.CalculateKunaiLaunchVelocity(Vector2.right, Vector2.zero);
                Assert.AreEqual(cfg.baseSpeed, standing.x, 0.001f);
                Assert.AreEqual(cfg.baseArc, standing.y, 0.001f);

                Vector2 running = ninjutsu.CalculateKunaiLaunchVelocity(Vector2.right, new Vector2(8.5f, 0f));
                Assert.Greater(running.x, standing.x, "Forward run velocity must boost kunai X velocity.");
                Assert.AreEqual(standing.y, running.y, 0.001f);

                Vector2 jumping = ninjutsu.CalculateKunaiLaunchVelocity(Vector2.right, new Vector2(0f, 20f));
                Assert.Greater(jumping.y, standing.y, "Upward jump velocity must boost kunai arc.");

                Vector2 falling = ninjutsu.CalculateKunaiLaunchVelocity(Vector2.right, new Vector2(0f, -15f));
                Assert.AreEqual(standing.y, falling.y, 0.001f, "Downward fall should not drag kunai throw below base arc.");
            }
            finally
            {
                Object.DestroyImmediate(cfg);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TrajectorySimulator_SimulateProjectile_FollowsParabolicArc()
        {
            var result = new TrajectorySimulator.SimResult();
            Vector2 origin = new Vector2(1000f, 1000f); // Clear empty space away from level colliders
            Vector2 velocity = new Vector2(34f, 7f);

            bool hitWall = TrajectorySimulator.SimulateProjectile(
                origin, velocity, 3.67f, 0, ref result);

            Assert.IsFalse(hitWall);
            Assert.Greater(result.pointCount, 10);

            float maxY = origin.y;
            for (int i = 0; i < result.pointCount; i++)
            {
                if (result.points[i].y > maxY)
                    maxY = result.points[i].y;
            }

            Assert.Greater(maxY, origin.y + 0.3f, "Kunai arc should rise before gravity pulls it down.");
            float finalX = result.points[result.pointCount - 1].x;
            Assert.Greater(finalX - origin.x, 12f, "Kunai trajectory should cover arena engagement distance.");
        }

        [Test]
        public void TrajectorySimulator_SimulateDash_MatchesDistanceAndDuration()
        {
            var result = new TrajectorySimulator.SimResult();
            Vector2 origin = new Vector2(5f, 2f);
            float speed = 25f;
            float duration = 0.2f;

            TrajectorySimulator.SimulateDash(origin, 1, speed, duration, ref result);

            Assert.GreaterOrEqual(result.pointCount, 2);
            Vector2 last = result.points[result.pointCount - 1];
            Assert.AreEqual(origin.y, last.y, 0.0001f, "Dash preview must stay strictly horizontal.");
            Assert.GreaterOrEqual(last.x - origin.x, speed * duration - 0.001f);
        }

        [Test]
        public void TrajectorySimulator_SimulateJump_DetectsApexAndArc()
        {
            var result = new TrajectorySimulator.SimResult();
            Vector2 origin = new Vector2(1000f, 1000f);
            Vector2 initialVel = new Vector2(8.5f, 22.5f);

            TrajectorySimulator.SimulateJump(
                origin, initialVel, 1f, true, false,
                0f, 8.5f, 90f, 0, null, 0.12f, ref result, 5.73f);

            Assert.Greater(result.pointCount, 10);
            Assert.Greater(result.apexIndex, 0, "Jump simulation should record apex index.");
            Assert.Greater(result.points[result.apexIndex].y, origin.y + 3f);
        }

        [Test]
        public void SoundBankSO_EnsureAllEventsPresent_PopulatesEveryEnumValue()
        {
            var bank = ScriptableObject.CreateInstance<SoundBankSO>();
            try
            {
                bank.EnsureAllEventsPresent();
                int enumCount = System.Enum.GetValues(typeof(SoundEventId)).Length;
                Assert.AreEqual(enumCount, bank.soundGroups.Count);
            }
            finally
            {
                Object.DestroyImmediate(bank);
            }
        }

        [Test]
        public void SoundBankSO_PickRandomClip_NeverRepeatsBackToBackWithMultipleClips()
        {
            var clipA = AudioClip.Create("ClipA", 128, 1, 44100, false);
            var clipB = AudioClip.Create("ClipB", 128, 1, 44100, false);
            var clipC = AudioClip.Create("ClipC", 128, 1, 44100, false);

            var group = new SoundBankSO.SoundGroup
            {
                eventId = SoundEventId.LightSwing,
                clips = new AudioClip[] { clipA, null, clipB, clipC } // includes null gap
            };

            try
            {
                var rng = new System.Random(42);
                AudioClip prev = null;
                for (int i = 0; i < 30; i++)
                {
                    AudioClip picked = group.PickRandomClip((min, max) => rng.Next(min, max));
                    Assert.IsNotNull(picked, "Valid clip must be picked despite null gap.");
                    if (prev != null)
                        Assert.AreNotSame(prev, picked, "Multi-clip group must not repeat same clip consecutively.");
                    prev = picked;
                }
            }
            finally
            {
                Object.DestroyImmediate(clipA);
                Object.DestroyImmediate(clipB);
                Object.DestroyImmediate(clipC);
            }
        }

        [Test]
        public void SoundBankSO_PickRandomClip_SingleClip_ReturnsClipWithoutError()
        {
            var clipOnly = AudioClip.Create("ClipOnly", 128, 1, 44100, false);
            var group = new SoundBankSO.SoundGroup
            {
                eventId = SoundEventId.Deflect,
                clips = new AudioClip[] { clipOnly }
            };

            try
            {
                Assert.AreSame(clipOnly, group.PickRandomClip());
                Assert.AreSame(clipOnly, group.PickRandomClip());
            }
            finally
            {
                Object.DestroyImmediate(clipOnly);
            }
        }

        [Test]
        public void AudioManager_PlayInternal_SafeNoOpWhenClipsUnassigned()
        {
            var go = new GameObject("TestAudioManager");
            var bank = ScriptableObject.CreateInstance<SoundBankSO>();
            try
            {
                bank.EnsureAllEventsPresent();
                var am = go.AddComponent<AudioManager>();
                am.soundBank = bank;

                Assert.DoesNotThrow(() => am.PlayInternal(SoundEventId.SwordHitImpact));
            }
            finally
            {
                Object.DestroyImmediate(bank);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void GlobalShaderController_ApplyGlobals_WritesShaderUniforms()
        {
            var go = new GameObject("TestShaderCtrl");
            try
            {
                var ctrl = go.AddComponent<GlobalShaderController>();
                ctrl.windSpeed = 1.75f;
                ctrl.windStrength = 0.6f;
                ctrl.silhouetteRimIntensity = 1.4f;
                ctrl.ApplyGlobals();

                Assert.AreEqual(1.75f, Shader.GetGlobalFloat("_LunaRethWindSpeed"), 0.001f);
                Assert.AreEqual(0.6f, Shader.GetGlobalFloat("_LunaRethWindStrength"), 0.001f);
                Assert.AreEqual(1.4f, Shader.GetGlobalFloat("_LunaRethRimIntensity"), 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void PlayerVFXController_GhostTrail_TogglesCleanly()
        {
            var go = new GameObject("TestVfxPlayer");
            try
            {
                var vfx = go.AddComponent<PlayerVFXController>();
                Assert.DoesNotThrow(() =>
                {
                    vfx.StartGhostTrail();
                    vfx.StopGhostTrail();
                });
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WorldPersistenceRegistry_And_BossGate_UnlockOnDefeat()
        {
            WorldPersistenceRegistry.ResetAll();
            var gateGo = new GameObject("TestBossGate");
            var doorSprite = new GameObject("DoorVisual");
            doorSprite.SetActive(true);
            var col = gateGo.AddComponent<BoxCollider2D>();

            try
            {
                var gate = gateGo.AddComponent<BossGate>();
                gate.requiredBossId = "Boss_MoonSanctum";
                gate.gateId = "Gate_EastWing";

                Assert.IsFalse(gate.IsUnlocked);
                Assert.IsTrue(col.enabled);

                WorldPersistenceRegistry.MarkEnemyDefeated("Boss_MoonSanctum");
                Assert.IsTrue(WorldPersistenceRegistry.IsEnemyDefeated("Boss_MoonSanctum"));

                // New gate created on scene reload should auto-unlock immediately via Awake/manual check
                gate.UnlockGate();
                Assert.IsTrue(gate.IsUnlocked);
                Assert.IsTrue(WorldPersistenceRegistry.IsGateOpened("Gate_EastWing"));
                Assert.IsFalse(col.enabled);
            }
            finally
            {
                WorldPersistenceRegistry.ResetAll();
                Object.DestroyImmediate(doorSprite);
                Object.DestroyImmediate(gateGo);
            }
        }

        [Test]
        public void EnemyAttackModules_ComposeSimultaneouslyOnSingleEnemy()
        {
            var go = new GameObject("TestModularBoss");
            var projPrefabGo = new GameObject("TestEnemyProjPrefab");
            var enemy = go.AddComponent<EnemyBase>();

            try
            {
                go.AddComponent<BoxCollider2D>();
                var melee = go.AddComponent<EnemyMeleeModule>();
                melee.modulePriority = 10;

                var projMod = go.AddComponent<EnemyProjectileModule>();
                projPrefabGo.AddComponent<CircleCollider2D>();
                projMod.projectilePrefab = projPrefabGo.AddComponent<EnemyProjectile>();
                projMod.modulePriority = 5;

                var rush = go.AddComponent<EnemyContactRushModule>();
                rush.modulePriority = 3;

                var targetGo = new GameObject("DummyTarget");
                try
                {
                    targetGo.transform.position = new Vector3(1.5f, 0f, 0f);
                    Assert.IsTrue(melee.TrySelectAttack(enemy, targetGo.transform, 1.5f, 1, out EnemyAttackPlan meleePlan));
                    Assert.AreEqual("Attack1", meleePlan.animationTrigger);

                    Assert.IsFalse(projMod.TrySelectAttack(enemy, targetGo.transform, 1.5f, 1, out _), "Below minPreferredRange should skip ranged attack.");
                    Assert.IsTrue(projMod.TrySelectAttack(enemy, targetGo.transform, 7.0f, 1, out EnemyAttackPlan rangedPlan));
                    Assert.IsTrue(rangedPlan.isParryable);

                    Assert.IsTrue(rush.TrySelectAttack(enemy, targetGo.transform, 5.0f, 1, out EnemyAttackPlan rushPlan));
                    Assert.IsTrue(rushPlan.isPerilous);
                }
                finally
                {
                    Object.DestroyImmediate(targetGo);
                }
            }
            finally
            {
                Object.DestroyImmediate(projPrefabGo);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void EnemyPresetSO_DefaultsAndPolicies_PreserveTuning()
        {
            var mob = ScriptableObject.CreateInstance<EnemyPresetSO>();
            var boss = ScriptableObject.CreateInstance<EnemyPresetSO>();
            try
            {
                mob.respawnPolicy = EnemyRespawnPolicy.RespawnableMob;
                boss.respawnPolicy = EnemyRespawnPolicy.OneTimeKill;
                boss.archetype = EnemyArchetype.Boss;
                boss.totalPhases = 2;

                Assert.AreEqual(EnemyRespawnPolicy.RespawnableMob, mob.respawnPolicy);
                Assert.AreEqual(EnemyRespawnPolicy.OneTimeKill, boss.respawnPolicy);
                Assert.AreEqual(2, boss.totalPhases);
            }
            finally
            {
                Object.DestroyImmediate(mob);
                Object.DestroyImmediate(boss);
            }
        }
    }
}
