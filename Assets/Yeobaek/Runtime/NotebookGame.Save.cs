using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Yeobaek
{
    public sealed partial class NotebookGame
    {
        // PlayerPrefs는 Windows에서는 사용자별 저장소, WebGL에서는 브라우저의 영구 저장소를 사용한다.
        public const string CampaignSaveKey = "FLIPSIDE.Campaign.Save.v1";
        private const int SaveVersion = 1;

        [Serializable]
        private sealed class CampaignSave
        {
            public int version = SaveVersion;
            public int seed;
            public bool vary;
            // 필드가 없는 예전 저장은 기존 전투 규칙으로 재생한다.
            public bool tacticalPlay;
            public bool bossCombo;
            public bool exactFinish;
            public bool bookmarks;
            public string rules;
            public long started;
            public List<CampaignCommand> commands = new List<CampaignCommand>();
        }

        private CampaignSave activeSave;
        private bool practiceReturnToSave;
        public bool HasSavedRun => PlayerPrefs.HasKey(CampaignSaveKey);
        public bool IsSavingCampaign => activeSave != null;
        public string SaveNotice { get; private set; } = "";

        // 데이터가 달라진 빌드에서 과거 명령을 잘못 재현하지 않도록 콘텐츠 서명을 저장한다.
        private static string RulesSignature(Rules rules)
        {
            string json = JsonUtility.ToJson(rules);
            uint hash = 2166136261;
            foreach (char c in json) hash = unchecked((hash ^ c) * 16777619);
            return hash.ToString("X8");
        }

        private void BeginCampaignSave(uint runSeed, bool vary)
        {
            AttachSave(new CampaignSave
            {
                seed = unchecked((int)runSeed), vary = vary, tacticalPlay = Battle.TacticalPlay, bossCombo = Battle.BossComboEnabled,
                exactFinish = Battle.ExactFinishEnabled, bookmarks = Battle.BookmarksEnabled,
                rules = RulesSignature(Battle.Rules), started = Battle.Stats.Start.Ticks
            });
            PersistCampaign();
        }

        private void AttachSave(CampaignSave save)
        {
            activeSave = save;
            Battle.CommandCommitted += RecordCampaignCommand;
        }

        private void DetachSave()
        {
            Battle.CommandCommitted -= RecordCampaignCommand;
            activeSave = null;
        }

        private void RecordCampaignCommand(CampaignCommand command)
        {
            if (activeSave == null) return;
            activeSave.commands.Add(command);
            PersistCampaign();
        }

        private void PersistCampaign()
        {
            if (activeSave == null) return;
            try
            {
                if (Battle.Phase is Phase.Won or Phase.Lost)
                {
                    PlayerPrefs.DeleteKey(CampaignSaveKey);
                    PlayerPrefs.Save();
                    DetachSave();
                }
                else
                {
                    PlayerPrefs.SetString(CampaignSaveKey, JsonUtility.ToJson(activeSave));
                    PlayerPrefs.Save();
                }
                SaveNotice = "";
            }
            catch (Exception error)
            {
                SaveNotice = "저장 실패";
                Debug.LogWarning($"Campaign save failed: {error.Message}");
            }
        }

        public void ContinueRun()
        {
            if (InputLocked || PauseOpen || SettingsOpen || HelpOpen ||
                Battle.Phase != Phase.Title || !HasSavedRun) return;
            PlayClick();
            StartCoroutine(RestoreCampaign());
        }

        private IEnumerator RestoreCampaign()
        {
            InputLocked = true;
            SaveNotice = "불러오는 중";
            Refresh();
            yield return null;

            CampaignSave saved = null;
            Battle restored = null;
            string failure = null;
            try
            {
                saved = JsonUtility.FromJson<CampaignSave>(PlayerPrefs.GetString(CampaignSaveKey));
                if (saved == null || saved.version != SaveVersion || saved.commands == null)
                    throw new InvalidOperationException("Invalid campaign save.");
                var rules = catalog.CreateRules();
                if (saved.rules != RulesSignature(rules))
                {
                    // 구버전도 전체 규칙 서명이 일치할 때만 해당 배치로 이어간다.
                    rules = catalog.CreateRules(legacyOpening: true);
                    if (saved.rules != RulesSignature(rules))
                        throw new InvalidOperationException("Save version or rules differ.");
                }
                restored = new Battle(rules, unchecked((uint)saved.seed), varyEncounters: saved.vary, tacticalPlay: saved.tacticalPlay, bossCombo: saved.bossCombo,
                    exactFinish: saved.exactFinish, bookmarks: saved.bookmarks);
                restored.StartStage();
                restored.Stats.Start = new DateTime(saved.started, DateTimeKind.Utc);
            }
            catch (Exception error) { failure = error.Message; }

            if (failure == null)
            {
                for (int i = 0; i < saved.commands.Count; i++)
                {
                    try
                    {
                        if (saved.commands[i] == null || !saved.commands[i].Apply(restored))
                            throw new InvalidOperationException($"Invalid saved command {i}.");
                    }
                    catch (Exception error) { failure = error.Message; break; }
                    // 긴 원정도 브라우저의 단일 프레임을 오래 점유하지 않는다.
                    if ((i + 1) % 24 == 0) yield return null;
                }
            }

            if (failure != null)
            {
                SaveNotice = "불러오기 실패";
                InputLocked = false;
                Debug.LogWarning($"Campaign restore failed: {failure}");
                Refresh();
                yield break;
            }

            DetachSave();
            guide.Reset();
            Battle = restored;
            Battle.Events.Clear();
            AttachSave(saved);
            PersistCampaign(); // 종료된 판의 저장도 이 시점에 정리한다.
            InputLocked = false;
            audioPlayer.SetMenuMusic(false);
            EnterBattle();
        }
    }
}
