using PPPredictor.Core;
using PPPredictor.Core.DataType;
using PPPredictor.Core.DataType.MapPool;
using PPPredictor.Data.DisplayInfos;
using PPPredictor.Shared.Interfaces;
using PPPredictor.Shared.Predictor;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using static PPPredictor.Core.DataType.Enums;

namespace PPPredictor.Shared.Manager
{
    public abstract class PPPredictorMgrBase

    {
        internal readonly WebSocketMgrBase _websocketMgr;
        private const string _beatleaderSyncUrlIdentifier = ".beatleader.";
        internal List<IPPPredictor> _lsPPPredictor;
        private int index = 0;
        private IPPPredictor _currentPPPredictor;
        private bool isLeftArrowActive = false;
        private bool isRightArrowActive = false;
        private bool isMapPoolDropDownActive = true;
        private bool isLeaderboardNavigationActive = false;
        private int _loadingCounter = 0;
        private bool _isFetchingScores = false;
        private string _fetchProgressPrefix = string.Empty;

        private PPPredictor.Core.DataType.BeatSaberEncapsulation.GameplayModifiers _gameplayModifiers = null;
        private PPPBeatMapInfo _beatMapInfo = null;

        public event EventHandler<bool> ViewActivated;
        internal event EventHandler<bool> OnDataLoading;
        internal event EventHandler<string> OnLoadingStatus;
        internal  event EventHandler<DisplaySessionInfo> OnDisplaySessionInfo;
        internal  event EventHandler<DisplayPPInfo> OnDisplayPPInfo;
        internal  event EventHandler OnMapPoolRefreshed;
        internal event EventHandler OnScoreFetchStateChanged;

        public IPPPredictor CurrentPPPredictor { get => _currentPPPredictor; }
        public bool IsLeftArrowActive { get => isLeftArrowActive; }
        public bool IsRightArrowActive { get => isRightArrowActive; }
        public bool IsMapPoolDropDownActive { get => isMapPoolDropDownActive; }
        public bool IsLeaderboardNavigationActive { get => isLeaderboardNavigationActive; }
        public bool IsFetchingScores { get => _isFetchingScores; }
        public bool NeedsScoreFetch { get => _currentPPPredictor != null && !_currentPPPredictor.AreScoresFetched; }

        public WebSocketMgrBase WebsocketMgr { get => _websocketMgr; }

        internal static CalculatorInstance CalculatorInstance;
        //Calculator created by this manager. The static one may already belong to a newer manager after an internal restart.
        private CalculatorInstance _ownCalculatorInstance;
        
        private float _percentage;

        public PPPredictorMgrBase(WebSocketMgrBase websocketMgr)
        {
            this._websocketMgr = websocketMgr;
            this._websocketMgr.OnScoreSet += WebsocketMgrOnOnScoreSet;
            _ = ResetPredictorsLogged(true);
        }

        private async Task ResetPredictorsLogged(bool isConstructor)
        {
            try
            {
                await ResetPredictors(isConstructor);
            }
            catch (Exception ex)
            {
                PluginBase.ErrorPrint($"PPPredictor ResetPredictors failed: {ex}");
            }
        }

        public abstract List<string> GetEnabledPlugins();
        public abstract PPPBeatMapInfo ScoreSaberSongCoreLookUp(PPPBeatMapInfo beatMapInfo);
        public abstract Task SetupSongDetails();
        public abstract void Initialize();
        public abstract void Dispose();

        public async Task ResetPredictors(bool isConstructor = false)
        {
            RefreshLeaderboardVisibilityByIPAPluginManager();
            _loadingCounter = 0;
            _lsPPPredictor = new List<IPPPredictor>();
            _currentPPPredictor = new PPPredictorDummy();
            if (!isConstructor)
            {
                _websocketMgr.CloseScoreWebSockets();
                CalculatorInstance.OnMessage -= Logging_OnMessage;
            }
            PluginBase.Log?.Debug("ResetPredictors: loading SongDetails");
            await SetupSongDetails();
            DisposeCalculator();
            PluginBase.Log?.Debug("ResetPredictors: creating calculator");
            CalculatorInstance = await CalculatorInstance.CreateAsync(
                PluginBase.ProfileInfo.ParseToSetting(await PluginBase.Instance.GetPlatformUserId()),
                PluginBase.ProfileInfo.DctleaderBoardData,
                (PPPBeatMapInfo beatMapInfo) => ScoreSaberSongCoreLookUp(beatMapInfo)
            );
            _ownCalculatorInstance = CalculatorInstance;
            CalculatorInstance.OnMessage += Logging_OnMessage;
            PluginBase.Log?.Debug("ResetPredictors: calculator ready");
            if (PluginBase.ProfileInfo.IsScoreSaberEnabled) _lsPPPredictor.Add(new Shared.Predictor.PPPredictor(Leaderboard.ScoreSaber, CalculatorInstance));
            if (PluginBase.ProfileInfo.IsBeatLeaderEnabled) _lsPPPredictor.Add(new Shared.Predictor.PPPredictor(Leaderboard.BeatLeader, CalculatorInstance));
            if (PluginBase.ProfileInfo.IsHitBloqEnabled) _lsPPPredictor.Add(new Shared.Predictor.PPPredictor(Leaderboard.HitBloq, CalculatorInstance));
            if (PluginBase.ProfileInfo.IsAccSaberEnabled) _lsPPPredictor.Add(new Shared.Predictor.PPPredictor(Leaderboard.AccSaber, CalculatorInstance));
            if (_lsPPPredictor.Count == 0)
            {
                _lsPPPredictor.Add(new Shared.Predictor.PPPredictor(Leaderboard.NoLeaderboard, CalculatorInstance));
            }


            index = _lsPPPredictor.FindIndex(x => x.LeaderBoardName == PluginBase.ProfileInfo.LastLeaderBoardSelected);
            if (index >= 0)
            {
                _currentPPPredictor = _lsPPPredictor[index];
            }
            else
            {
                _currentPPPredictor = _lsPPPredictor[0];
            }
            foreach (IPPPredictor pPPredictor in _lsPPPredictor)
            {
                pPPredictor.Percentage = _percentage;
                pPPredictor.OnDataLoading += PPPredictor_OnDataLoading;
                pPPredictor.OnDisplayPPInfo += PPPredictor_OnDisplayPPInfo;
                pPPredictor.OnDisplaySessionInfo += PPPredictor_OnDisplaySessionInfo;
                pPPredictor.OnMapPoolRefreshed += PPPredictor_OnMapPoolRefreshed;
            }
            if(isConstructor && PluginBase.ProfileInfo.RefreshAllLeaderboards)
            {
                //Case when the leaderboard info is cleared while loading from json, start refresh of scores
                foreach (var item in _lsPPPredictor)
                {
                    if(item.LeaderBoardName == CurrentPPPredictor.LeaderBoardName)
                    {
                        CurrentPPPredictor.SetActive(true);
                    }
                    else
                    {
                        item.ResetDisplay(false);
                    }
                }
            }
            else
            {
                CurrentPPPredictor.SetActive(true);
            }
            SetNavigationArrowInteractivity();
            _websocketMgr.CreateScoreWebSockets();

            if (_beatMapInfo != null) await UpdateCurrentBeatMapInfos(_beatMapInfo, _gameplayModifiers);
            PluginBase.Log?.Debug("ResetPredictors: done");
        }

        /// <summary>
        /// Stop the calculator of this manager, this cancels a running score download so it does not keep going
        /// in the background after an internal restart or a settings change.
        /// </summary>
        protected void DisposeCalculator()
        {
            if (_ownCalculatorInstance == null) return;
            _ownCalculatorInstance.OnMessage -= Logging_OnMessage;
            _ownCalculatorInstance.Dispose();
            _ownCalculatorInstance = null;
        }

        private void Logging_OnMessage(object sender, LoggingMessage e)
        {
            switch (e.loggingType)
            {
                case LoggingMessage.LoggingType.Error:
                    PluginBase.ErrorPrint(e.message);
                    break;
                case LoggingMessage.LoggingType.DebugNetworkPrint:
                    PluginBase.DebugNetworkPrint(e.message, e.leaderboard);
                    break;
                case LoggingMessage.LoggingType.LoadingStatus:
                    OnLoadingStatus?.Invoke(this, $"{_fetchProgressPrefix}{e.message}");
                    break;
                default:
                    return;
            }
        }

        private void RefreshLeaderboardVisibilityByIPAPluginManager()
        {
            List<string> lsEnabledPlugin = GetEnabledPlugins();
            PluginBase.ProfileInfo.IsScoreSaberEnabled = lsEnabledPlugin.FirstOrDefault(x => x == Leaderboard.ScoreSaber.ToString()) != null;
            PluginBase.ProfileInfo.IsBeatLeaderEnabled = lsEnabledPlugin.FirstOrDefault(x => x == Leaderboard.BeatLeader.ToString()) != null;
            PluginBase.ProfileInfo.IsHitBloqEnabled = lsEnabledPlugin.FirstOrDefault(x => x == CultureInfo.CurrentCulture.TextInfo.ToTitleCase(Leaderboard.HitBloq.ToString())) != null;
            PluginBase.ProfileInfo.IsAccSaberModPresent = lsEnabledPlugin.FirstOrDefault(x => x == Leaderboard.AccSaber.ToString()) != null;
            if (PluginBase.ProfileInfo.IsAccSaberModPresent) PluginBase.ProfileInfo.IsAccSaberEnabled = true;
            PluginBase.ProfileInfo.IsAccSaberEnabled = ((PluginBase.ProfileInfo.IsBeatLeaderEnabled || PluginBase.ProfileInfo.IsScoreSaberEnabled) && (PluginBase.ProfileInfo.IsAccSaberEnabledManual || PluginBase.ProfileInfo.IsAccSaberModPresent));
        }

        public void RestartOverlayServer()
        {
            _websocketMgr.RestartOverlayServer();
        }

        protected  void PPPredictor_OnMapPoolRefreshed(object sender, EventArgs e)
        {
            OnMapPoolRefreshed?.Invoke(this, null);
        }

        #region event handler
        protected  void PPPredictor_OnDisplaySessionInfo(object sender, DisplaySessionInfo displaySessionInfo)
        {
            OnDisplaySessionInfo?.Invoke(this, displaySessionInfo);
        }

        protected  void PPPredictor_OnDisplayPPInfo(object sender, DisplayPPInfo displayPPInfo)
        {
            OnDisplayPPInfo?.Invoke(this, displayPPInfo);
        }

        protected void PPPredictor_OnDataLoading(object sender, bool isDataLoading)
        {
            _loadingCounter = Math.Max(_loadingCounter + (isDataLoading ? +1 : -1), 0);
            if ((isDataLoading && _loadingCounter == 1) || (!isDataLoading && !IsDataLoading()))
            {
                OnDataLoading?.Invoke(this, isDataLoading);
            }
        }

        public bool IsDataLoading()
        {
            return _loadingCounter > 0;
        }
        #endregion

        public void CyclePredictors(int offset, bool triggerMapPoolRefresh = true)
        {
            _lsPPPredictor.ForEach(item => item.SetActive(false));
            index = Math.Min(Math.Max((index + offset), 0), _lsPPPredictor.Count() - 1);
            _currentPPPredictor = _lsPPPredictor[index];
            //CurrentPPPredictor.SetActive(true);
            PluginBase.ProfileInfo.LastLeaderBoardSelected = CurrentPPPredictor.LeaderBoardName;
            SetNavigationArrowInteractivity(triggerMapPoolRefresh);
        }

        private void SetNavigationArrowInteractivity(bool triggerMapPoolRefresh = true)
        {
            if (_lsPPPredictor.Count() == 1) isLeaderboardNavigationActive = false;
            else isLeaderboardNavigationActive = true;
            isLeftArrowActive = index > 0;
            isRightArrowActive = index < _lsPPPredictor.Count() - 1;
            isMapPoolDropDownActive = CurrentPPPredictor.MapPoolOptions.Count() > 1;
            CurrentPPPredictor.CalculatePP();
            if(triggerMapPoolRefresh) OnMapPoolRefreshed?.Invoke(this, null);
        }

        public void ChangeGameplayModifiers(PPPredictor.Core.DataType.BeatSaberEncapsulation.GameplayModifiers gameplayModifiers)
        {
            _gameplayModifiers = gameplayModifiers;
            foreach (var item in _lsPPPredictor)
            {
                item.ChangeGameplayModifiers(gameplayModifiers);
            }
        }

        public void DifficultyChanged(PPPBeatMapInfo beatMapInfo)
        {
            _beatMapInfo = beatMapInfo;
            foreach (var item in _lsPPPredictor)
            {
                item.DifficultyChanged(beatMapInfo);
            }
        }

        public void UpdateCurrentAndCheckResetSession(bool v)
        {
            _currentPPPredictor.UpdateCurrentAndCheckResetSession(v, false);
        }

        public void RefreshCurrentData(int v, bool doPlayerFetch, bool refreshStars = false)
        {
            foreach (var item in _lsPPPredictor)
            {
                item.RefreshCurrentData(v, doPlayerFetch, refreshStars);
            }
        }

        /// <summary>
        /// Fetch only new scores: the displayed leaderboard is always refreshed, other leaderboards only when
        /// their scores were already downloaded (never opened ones load when they are selected).
        /// </summary>
        public void RefreshProfile()
        {
            foreach (var item in _lsPPPredictor)
            {
                if (item == _currentPPPredictor || item.HasCachedScores())
                {
                    item.RefreshCurrentData(10, true);
                }
            }
        }

        /// <summary>
        /// Download the scores of the selected map pool of every leaderboard that was not fetched yet, one after
        /// the other. Scores are never downloaded automatically for a pool that was not fetched before, the user
        /// starts it from the UI.
        /// </summary>
        public async Task FetchScores()
        {
            if (_isFetchingScores || _lsPPPredictor == null) return;
            _isFetchingScores = true;
            OnScoreFetchStateChanged?.Invoke(this, EventArgs.Empty);
            try
            {
                List<IPPPredictor> lsToFetch = _lsPPPredictor.Where(x => !x.AreScoresFetched).ToList();
                CalculatorInstance calculatorInstance = _ownCalculatorInstance;
                for (int i = 0; i < lsToFetch.Count; i++)
                {
                    //Stop when the manager was disposed (internal restart) or the predictors were rebuilt
                    if (calculatorInstance == null || calculatorInstance.IsDisposed || calculatorInstance != _ownCalculatorInstance) break;
                    _fetchProgressPrefix = lsToFetch.Count > 1 ? $"({i + 1} / {lsToFetch.Count}) " : string.Empty;
                    OnLoadingStatus?.Invoke(this, $"{_fetchProgressPrefix}Downloading your {lsToFetch[i].LeaderBoardName} scores.");
                    try
                    {
                        await lsToFetch[i].FetchScores();
                    }
                    catch (Exception ex)
                    {
                        PluginBase.ErrorPrint($"PPPredictor FetchScores {lsToFetch[i].LeaderBoardName} failed: {ex}");
                    }
                }
            }
            finally
            {
                _fetchProgressPrefix = string.Empty;
                _isFetchingScores = false;
                OnScoreFetchStateChanged?.Invoke(this, EventArgs.Empty);
                OnMapPoolRefreshed?.Invoke(this, null);
            }
        }

        public void SetPercentage(float percentage)
        {
            _percentage = percentage;
            foreach (var item in _lsPPPredictor)
            {
                item.Percentage = percentage;
            }
        }

        public double GetPercentage()
        {
            foreach (var item in _lsPPPredictor)
            {
                return item.Percentage;
            }
            return 0;
        }

        public void ResetDisplay(bool resetAll)
        {
            foreach (var item in _lsPPPredictor)
            {
                item.ResetDisplay(resetAll);
            }
        }

        public double GetPPAtPercentageForCalculator(Leaderboard leaderBoardName, double percentage, bool levelFailed, bool levelPaused, PPPBeatMapInfo beatMapInfo)
        {
            IPPPredictor predictor = _lsPPPredictor.Find(x => x.LeaderBoardName == leaderBoardName.ToString());
            if (predictor != null)
            {
                return predictor.CalculatePPatPercentage(percentage, beatMapInfo, levelFailed, levelPaused); ;
            }
            return 0;
        }
        public string GetPPSuffixForLeaderboard(Leaderboard leaderBoardName)
        {
            IPPPredictor predictor = _lsPPPredictor.Find(x => x.LeaderBoardName == leaderBoardName.ToString());
            if (predictor != null)
            {
                return predictor.PPSuffix;
            }
            return string.Empty;
        }

        public double GetMaxPPForCalculator(Leaderboard leaderBoardName)
        {
            IPPPredictor predictor = _lsPPPredictor.Find(x => x.LeaderBoardName == leaderBoardName.ToString());
            if (predictor != null)
            {
                return predictor.CalculateMaxPP(); ;
            }
            return 0;
        }

        public async Task<PPPBeatMapInfo> GetModifiedBeatMapInfo(Leaderboard leaderBoardName, PPPredictor.Core.DataType.BeatSaberEncapsulation.GameplayModifiers gameplayModifiers)
        {
            IPPPredictor predictor = _lsPPPredictor.Find(x => x.LeaderBoardName == leaderBoardName.ToString());
            if (predictor != null)
            {
                return await predictor.GetModifiedBeatMapInfo(gameplayModifiers);

            }
            return new PPPBeatMapInfo();
        }

        public bool IsRanked(Leaderboard leaderBoardName)
        {
            IPPPredictor predictor = _lsPPPredictor.Find(x => x.LeaderBoardName == leaderBoardName.ToString());
            if (predictor != null)
            {
                return predictor.IsRanked();
            }
            return false;
        }

        public double GetPPGainForCalculator(Leaderboard leaderBoardName, double pp)
        {
            IPPPredictor predictor = _lsPPPredictor.Find(x => x.LeaderBoardName == leaderBoardName.ToString());
            if (predictor != null)
            {
                return predictor.CalculatePPGain(pp); ;
            }
            return 0;
        }

        public double? GetPersonalBest(Leaderboard leaderBoardName)
        {
            IPPPredictor predictor = _lsPPPredictor.Find(x => x.LeaderBoardName == leaderBoardName.ToString());
            if (predictor != null)
            {
                return predictor.GetPersonalBest(); ;
            }
            return null;
        }

        public string GetLeaderboardIcon(Leaderboard leaderBoardName)
        {
            IPPPredictor predictor = _lsPPPredictor.Find(x => x.LeaderBoardName == leaderBoardName.ToString());
            if (predictor != null)
            {
                return predictor.LeaderBoardIcon;
            }
            return string.Empty;
        }
        public string GetMapPoolIcon(Leaderboard leaderBoardName)
        {
            IPPPredictor predictor = _lsPPPredictor.Find(x => x.LeaderBoardName == leaderBoardName.ToString());
            if (predictor != null)
            {
                return predictor.MapPoolIcon;
            }
            return string.Empty;
        }

        public async Task<byte[]> GetLeaderboardIconData(Leaderboard leaderBoardName)
        {
            IPPPredictor predictor = _lsPPPredictor.Find(x => x.LeaderBoardName == leaderBoardName.ToString());
            if (predictor != null)
            {
                if(predictor.MapPoolIconData == null)
                {
                    await predictor.GetMapPoolIconData();
                }
                return predictor.MapPoolIconData;
            }
            return null;
        }

        public void ActivateView(bool activate)
        {
            ViewActivated?.Invoke(this, activate);
        }

        public List<object> GetMapPoolsFromLeaderboard(Leaderboard leaderBoardName)
        {
            IPPPredictor predictor = _lsPPPredictor.Find(x => x.LeaderBoardName == leaderBoardName.ToString());
            if (predictor != null)
            {
                return predictor.MapPoolOptions;
            }
            return new List<object>();
        }

        public async Task UpdateCurrentBeatMapInfos(PPPBeatMapInfo beatMapInfo, PPPredictor.Core.DataType.BeatSaberEncapsulation.GameplayModifiers gameplayModifiers)
        {
            await Task.WhenAll(_lsPPPredictor.Select(predictor => predictor.UpdateCurrentBeatMapInfos(beatMapInfo, gameplayModifiers)));
        }

        public void FindPoolWithSyncURL(string syncURL)
        {
            if (PluginBase.ProfileInfo.IsPredictorSwitchBySyncUrlEnabled)
            {
                {
                    foreach (IPPPredictor predictor in _lsPPPredictor)
                    {
                        if (syncURL.Contains(_beatleaderSyncUrlIdentifier) && predictor.LeaderBoardName == Leaderboard.BeatLeader.ToString())
                        {
                            index = _lsPPPredictor.FindIndex(x => x.LeaderBoardName == predictor.LeaderBoardName);
                            CyclePredictors(0);
                            break;
                        }
                        PPPMapPoolShort mapPool = predictor.FindPoolWithSyncURL(syncURL);
                        if(mapPool != null)
                        {
                            predictor.CurrentMapPool = mapPool;
                            index = _lsPPPredictor.FindIndex(x => x.LeaderBoardName == predictor.LeaderBoardName);
                            CyclePredictors(0, false);
                            _ = RefreshPoolDisplay(500);
                            break;
                        }
                    }
                }
            }
        }

        public async Task RefreshPoolDisplay(int msDelay)
        {
            await Task.Delay(msDelay);
            OnMapPoolRefreshed?.Invoke(this, null);
        }
        
        internal void WebsocketMgrOnOnScoreSet(object sender, PPPScoreSetData e)
        {
            this.ScoreSet(e.leaderboardName, e);
        }

        public void ScoreSet(string leaderboardName, PPPScoreSetData data)
        {
            IPPPredictor predictor = _lsPPPredictor.Find(x => x.LeaderBoardName == leaderboardName);
            if (predictor != null)
            {
                predictor.ScoreSet(data);
            }
        }
    }
}
