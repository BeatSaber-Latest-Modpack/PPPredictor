using JetBrains.Annotations;
using System;
using System.Linq;
using System.Reflection;
using PPPredictor.Core.DataType;
using UnityEngine;
using PPPredictor.Shared.Data;
using SongCore;
namespace PPPredictor.Converter
{
    internal class Converter
    {
        public string GetCustomLevelHash(BeatmapLevel beatmapLevel)
        {
            return Collections.GetCustomLevelHash(beatmapLevel.levelID);
        }
        
        public PPPBeatMapInfo GetBeatMapInfo(BeatmapLevel selectedBeatmapLevel,BeatmapKey beatmapKey)
        {
            return new PPPBeatMapInfo(selectedBeatmapLevel != null ? GetCustomLevelHash(selectedBeatmapLevel) : null, ConvertBeatmapKey(beatmapKey));
        }
        
        public Core.DataType.BeatSaberEncapsulation.BeatmapKey ConvertBeatmapKey(BeatmapKey beatmapKey)
        {
            return new Core.DataType.BeatSaberEncapsulation.BeatmapKey
            {
#if BS_1_46_0
                serializedName = beatmapKey.characteristic.SerializedName(),
#else
                serializedName = beatmapKey.beatmapCharacteristic.serializedName,
#endif
                difficulty = GetBeatMapKeyDifficulty(beatmapKey.difficulty)
            };
        }

        private Core.DataType.Enums.BeatMapDifficulty GetBeatMapKeyDifficulty(BeatmapDifficulty diff)
        {
            switch (diff)
            {
                case BeatmapDifficulty.Easy:
                    return Core.DataType.Enums.BeatMapDifficulty.Easy;
                case BeatmapDifficulty.Normal:
                    return Core.DataType.Enums.BeatMapDifficulty.Normal;
                case BeatmapDifficulty.Hard:
                    return Core.DataType.Enums.BeatMapDifficulty.Hard;
                case BeatmapDifficulty.Expert:
                    return Core.DataType.Enums.BeatMapDifficulty.Expert;
                case BeatmapDifficulty.ExpertPlus:
                    return Core.DataType.Enums.BeatMapDifficulty.ExpertPlus;
                default:
                    return Core.DataType.Enums.BeatMapDifficulty.Easy;
            }
        }

        [CanBeNull]
        public Core.DataType.BeatSaberEncapsulation.GameplayModifiers ConvertGameplayModifiers(GameplaySetupViewController gameplaySetupViewController)
        {
            return gameplaySetupViewController?.gameplayModifiers != null ? ConvertGameplayModifiers(gameplaySetupViewController?.gameplayModifiers) : null;
        }

        public Core.DataType.BeatSaberEncapsulation.GameplayModifiers ConvertGameplayModifiers(GameplayModifiers gameplayModifiers)
        {
            if(gameplayModifiers == null)
            {
                return new Core.DataType.BeatSaberEncapsulation.GameplayModifiers();
            }
            return new Core.DataType.BeatSaberEncapsulation.GameplayModifiers
            {
                disappearingArrows = gameplayModifiers.disappearingArrows,
                songSpeed = GetSongSpeed(gameplayModifiers.songSpeed),
                ghostNotes = gameplayModifiers.ghostNotes,
                noArrows = gameplayModifiers.noArrows,
                noBombs = gameplayModifiers.noBombs,
                noFailOn0Energy = gameplayModifiers.noFailOn0Energy,
                enabledObstacleType = GetObstacleType(gameplayModifiers.enabledObstacleType),
                proMode = gameplayModifiers.proMode,
                smallCubes = gameplayModifiers.smallCubes,
                instaFail = gameplayModifiers.instaFail,
                energyType = GetEnergyType(gameplayModifiers.energyType),
                strictAngles = gameplayModifiers.strictAngles,
                zenMode = gameplayModifiers.zenMode,
                betterFasterSong = GetCustomModifierState("BFS"),
                betterSuperFast = GetCustomModifierState("BSF"),
            };
        }

        private static MethodInfo _hasModifierWithId;
        private static MethodInfo _getModifierState;

        /// <summary>
        /// Reads a custom modifier (e.g. BeatLeader's BFS/BSF) from ModifiersCore via reflection,
        /// so PPPredictor keeps working when ModifiersCore/BeatLeader are not installed.
        /// </summary>
        private static bool GetCustomModifierState(string id)
        {
            try
            {
                if (_getModifierState == null)
                {
                    Type modifiersManager = AppDomain.CurrentDomain.GetAssemblies()
                        .FirstOrDefault(a => a.GetName().Name == "ModifiersCore")
                        ?.GetType("ModifiersCore.ModifiersManager");
                    if (modifiersManager == null) return false;
                    _hasModifierWithId = modifiersManager.GetMethod("HasModifierWithId", new[] { typeof(string) });
                    _getModifierState = modifiersManager.GetMethod("GetModifierState", new[] { typeof(string) });
                    if (_hasModifierWithId == null || _getModifierState == null)
                    {
                        _getModifierState = null;
                        return false;
                    }
                }
                return (bool)_hasModifierWithId.Invoke(null, new object[] { id })
                    && (bool)_getModifierState.Invoke(null, new object[] { id });
            }
            catch (Exception ex)
            {
                Plugin.WarnPrint($"Could not read custom modifier {id}: {ex.Message}");
                return false;
            }
        }

        private Core.DataType.BeatSaberEncapsulation.GameplayModifiers.SongSpeed GetSongSpeed(GameplayModifiers.SongSpeed speed)
        {
            switch (speed)
            {
                case GameplayModifiers.SongSpeed.Normal:
                    return Core.DataType.BeatSaberEncapsulation.GameplayModifiers.SongSpeed.Normal;
                case GameplayModifiers.SongSpeed.Faster:
                    return Core.DataType.BeatSaberEncapsulation.GameplayModifiers.SongSpeed.Faster;
                case GameplayModifiers.SongSpeed.Slower:
                    return Core.DataType.BeatSaberEncapsulation.GameplayModifiers.SongSpeed.Slower;
                case GameplayModifiers.SongSpeed.SuperFast:
                    return Core.DataType.BeatSaberEncapsulation.GameplayModifiers.SongSpeed.SuperFast;
                default:
                    return Core.DataType.BeatSaberEncapsulation.GameplayModifiers.SongSpeed.Normal;
            }
        }

        private Core.DataType.BeatSaberEncapsulation.GameplayModifiers.EnabledObstacleType GetObstacleType(GameplayModifiers.EnabledObstacleType obstacleType)
        {
            switch (obstacleType)
            {
                case GameplayModifiers.EnabledObstacleType.All:
                    return Core.DataType.BeatSaberEncapsulation.GameplayModifiers.EnabledObstacleType.All;
                case GameplayModifiers.EnabledObstacleType.FullHeightOnly:
                    return Core.DataType.BeatSaberEncapsulation.GameplayModifiers.EnabledObstacleType.FullHeightOnly;
                case GameplayModifiers.EnabledObstacleType.NoObstacles:
                    return Core.DataType.BeatSaberEncapsulation.GameplayModifiers.EnabledObstacleType.NoObstacles;
                default:
                    return Core.DataType.BeatSaberEncapsulation.GameplayModifiers.EnabledObstacleType.All;
            }
        }

        private Core.DataType.BeatSaberEncapsulation.GameplayModifiers.EnergyType GetEnergyType(GameplayModifiers.EnergyType energyType)
        {
            switch (energyType)
            {
                case GameplayModifiers.EnergyType.Bar:
                    return Core.DataType.BeatSaberEncapsulation.GameplayModifiers.EnergyType.Bar;
                case GameplayModifiers.EnergyType.Battery:
                    return Core.DataType.BeatSaberEncapsulation.GameplayModifiers.EnergyType.Battery;
                default:
                    return Core.DataType.BeatSaberEncapsulation.GameplayModifiers.EnergyType.Bar;
            }
        }
        
        public Vector3 SVectorToVector3(SVector3 s)
            => new Vector3(s.x, s.y, s.z);

        public SVector3 Vector3ToSVector(Vector3 v)
            => new SVector3(v.x, v.y, v.z);
    }
}
