using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class CandyGameManager : MonoBehaviour
{
    enum GameState
    {
        Countdown,
        Playing,
        Finished
    }

    const int PointsPerFace = 100;
    const int CompleteBonus = 500;
    const int RankingSize = 5;
    const string BestScoreKey = "ButterSlide.BestScore";
    const string RankingKeyPrefix = "ButterSlide.Ranking.";

    [Header("Game")]
    [SerializeField] TrayController tray;
    [SerializeField] CandyCoating candy;
    [SerializeField, Min(0f)] float countdownSeconds = 3f;
    [SerializeField, Min(1f)] float gameSeconds = 60f;
    [SerializeField, Min(0f)] float nextCandyDelay = 0.6f;

    [Header("HUD")]
    [SerializeField] TMP_Text scoreText;
    [SerializeField] TMP_Text timeText;
    [SerializeField] TMP_Text coatingText;

    [Header("Countdown")]
    [SerializeField] GameObject countdownPanel;
    [SerializeField] TMP_Text countdownNumber;

    [Header("Result")]
    [SerializeField] GameObject resultPanel;
    [SerializeField] TMP_Text finalScoreText;
    [SerializeField] TMP_Text bestScoreText;
    [SerializeField] TMP_Text rankingText;

    [SerializeField] AudioSource bgm;

    GameState state;
    Rigidbody candyBody;
    CandyFlip candyFlip;
    Vector3 spawnPosition;
    Quaternion spawnRotation;

    float countdownLeft;
    float timeLeft;
    float nextCandyTime = -1f;
    int deliveredScore;
    int bestScore;
    bool reloading;

    int CurrentCandyScore =>
        candy.CompletedFaces * PointsPerFace +
        (candy.CompletedFaces == 6 ? CompleteBonus : 0);

    int Score => deliveredScore + CurrentCandyScore;

    void Start()
    {
        if (tray == null || candy == null ||
            !candy.TryGetComponent(out candyBody) ||
            !candy.TryGetComponent(out candyFlip))
        {
            Debug.LogError(
                "なんかおかしいっすよ",
                this
            );
            enabled = false;
            return;
        }

        spawnPosition = candyBody.position;
        spawnRotation = candyBody.rotation;
        bestScore = PlayerPrefs.GetInt(BestScoreKey, 0);

        timeLeft = gameSeconds;
        countdownLeft = countdownSeconds;
        state = GameState.Countdown;

        SetGameplayEnabled(false);

        if (resultPanel != null)
            resultPanel.SetActive(false);

        if (countdownPanel != null)
            countdownPanel.SetActive(countdownLeft > 0f);

        if (countdownLeft <= 0f)
            BeginGame();

        RefreshHud();
    }

    void Update()
    {
        if (reloading)
            return;

        if (RestartPressed())
        {
            int buildIndex = gameObject.scene.buildIndex;

            if (buildIndex >= 0)
            {
                reloading = true;
                SceneManager.LoadSceneAsync(buildIndex);
                return;
            }
        }

        switch (state)
        {
            case GameState.Countdown:
                countdownLeft = Mathf.Max(0f, countdownLeft - Time.deltaTime);

                if (countdownLeft <= 0f)
                    BeginGame();

                break;

            case GameState.Playing:
                UpdateGame();
                break;
        }

        RefreshHud();
    }

    void BeginGame()
    {
        state = GameState.Playing;
        timeLeft = gameSeconds;
        SetGameplayEnabled(true);

        if (bgm != null) bgm.Play();

        if (countdownPanel != null)
            countdownPanel.SetActive(false);
    }

    void UpdateGame()
    {
        timeLeft = Mathf.Max(0f, timeLeft - Time.deltaTime);

        if (timeLeft <= 0f)
        {
            FinishGame();
            return;
        }

        if (candy.CompletedFaces == 6)
        {
            if (nextCandyTime < 0f)
                nextCandyTime = Time.time + nextCandyDelay;

            if (Time.time >= nextCandyTime)
            {
                deliveredScore += CurrentCandyScore;
                candy.ResetCoating();
                ResetCandyPosition();
                nextCandyTime = -1f;
            }
        }
        else if (candyBody.position.y < spawnPosition.y - 4f)
        {
            // 落下時は塗った面を保持して、トレーに戻す。
            ResetCandyPosition();
        }
    }

    void ResetCandyPosition()
    {
        candyBody.position = spawnPosition;
        candyBody.rotation = spawnRotation;
        candyBody.linearVelocity = Vector3.zero;
        candyBody.angularVelocity = Vector3.zero;
        candyBody.WakeUp();
    }

    void SetGameplayEnabled(bool isPlaying)
    {
        tray.enabled = isPlaying;
        candyFlip.enabled = isPlaying;
        candy.enabled = isPlaying;
    }

    void FinishGame()
    {
        state = GameState.Finished;
        SetGameplayEnabled(false);

        if (bgm != null) bgm.Stop();

        int finalScore = Score;

        if (finalScore > bestScore)
        {
            bestScore = finalScore;
            PlayerPrefs.SetInt(BestScoreKey, bestScore);
        }

        SaveRanking(finalScore);
        PlayerPrefs.Save();

        SetText(finalScoreText, $"{finalScore:N0} pt");
        SetText(bestScoreText, $"BEST  {bestScore:N0} pt");
        SetText(rankingText, BuildRankingText());

        if (resultPanel != null)
            resultPanel.SetActive(true);
    }

    void SaveRanking(int newScore)
    {
        for (int rank = 0; rank < RankingSize && newScore > 0; rank++)
        {
            string key = RankingKeyPrefix + rank;
            int oldScore = PlayerPrefs.GetInt(key, 0);

            if (newScore < oldScore)
                continue;

            PlayerPrefs.SetInt(key, newScore);
            newScore = oldScore;
        }
    }

    string BuildRankingText()
    {
        var ranking = new StringBuilder();

        for (int rank = 0; rank < RankingSize; rank++)
        {
            int points = PlayerPrefs.GetInt(RankingKeyPrefix + rank, 0);
            string value = points > 0 ? $"{points:N0} pt" : "—";

            if (rank > 0)
                ranking.AppendLine();

            ranking.Append($"{rank + 1}.   {value}");
        }

        return ranking.ToString();
    }

    void RefreshHud()
    {
        int seconds = Mathf.CeilToInt(timeLeft);

        SetText(scoreText, Score.ToString("N0"));
        SetText(timeText, seconds.ToString("00"));
        SetText(coatingText, $"CHOCOLATE  {candy.CompletedFaces} / 6");

        if (timeText != null)
        {
            timeText.color = state == GameState.Playing && seconds <= 10
                ? new Color32(214, 65, 104, 255)
                : new Color32(86, 55, 44, 255);
        }

        if (state == GameState.Countdown)
            SetText(countdownNumber, Mathf.CeilToInt(countdownLeft).ToString());
    }

    static void SetText(TMP_Text label, string value)
    {
        if (label != null)
            label.text = value;
    }

    bool RestartPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null &&
               Keyboard.current.rKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.R);
#else
        return false;
#endif
    }

    [ContextMenu("Reset Local High Scores")]
    void ResetLocalHighScores()
    {
        if (Application.isPlaying)
            return;

        PlayerPrefs.DeleteKey(BestScoreKey);

        for (int rank = 0; rank < RankingSize; rank++)
            PlayerPrefs.DeleteKey(RankingKeyPrefix + rank);

        PlayerPrefs.Save();
    }
}