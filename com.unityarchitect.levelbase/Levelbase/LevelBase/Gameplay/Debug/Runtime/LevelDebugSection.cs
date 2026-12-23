using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Game.GameDebug;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.LevelFlow;

namespace Game.Gameplay
{
    /// <summary>
    /// Debug popup section for the level being played: go back, replay or go to the next level, win or lose now,
    /// and play any level of the current mode. Every action goes through the real flow, so saves, analytics, result
    /// popups and ads behave as in play. Back, Replay, Next and Play level open a level directly, from any state, and
    /// save it as the next level to play, also when it is lower than the progress, so the game reopens there; the
    /// result popup's own Retry and Skip are tried by losing. A debug loss reports the reason <c>debug</c>.
    /// </summary>
    internal sealed class LevelDebugSection : IGameDebugSection
    {
        public const string LoseReason = "debug";

        private readonly IGameplayLevels _levels;
        private readonly Func<LevelSession> _session;
        private readonly Func<int, Task<bool>> _play;
        private string _number = "1";

        /// <param name="play">Opens a level and saves it as the next to play; null opens it only.</param>
        public LevelDebugSection(IGameplayLevels levels, Func<LevelSession> session,
            Func<int, Task<bool>> play = null)
        {
            _levels = levels ?? throw new ArgumentNullException(nameof(levels));
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _play = play ?? levels.PlayLevelAsync;
        }

        public int Order => 10;

        /// <summary>The floating Back and Next buttons shown over a level.</summary>
        public GameDebugShortcut BackShortcut => new GameDebugShortcut("< Back", BackAsync, InLevel);

        public GameDebugShortcut NextShortcut => new GameDebugShortcut("Next >", NextAsync, InLevel);

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder("level", "Level")
                .Value("Mode", () => _session()?.ModeId ?? "not in a level")
                .Value("Level", () => _levels.LevelNumber.ToString(CultureInfo.InvariantCulture))
                .Value("State", () => _levels.State.ToString())
                .Control(new DebugActionRow("Go to", new DebugButton("Back", BackAsync),
                    new DebugButton("Replay", ReplayAsync), new DebugButton("Next", NextAsync))).When(InLevel)
                .Control(new DebugActionRow("Result", new DebugButton("Win now", WinAsync),
                    new DebugButton("Lose now", LoseAsync, isDestructive: true))).When(IsPlaying)
                .NumberField("Level number", () => _number, value => _number = value?.Trim() ?? string.Empty, "1")
                .When(InLevel)
                .Button("Play level", PlayAsync).When(InLevel)
                .Build();
        }

        internal Task BackAsync(CancellationToken token) => GoToAsync(_levels.LevelNumber - 1);

        internal Task ReplayAsync(CancellationToken token) => GoToAsync(_levels.LevelNumber);

        internal Task NextAsync(CancellationToken token) => GoToAsync(_levels.LevelNumber + 1);

        private bool InLevel() => _session() != null;

        private bool IsPlaying() => _session() != null && _levels.State == LevelFlowState.Playing;

        private Task WinAsync(CancellationToken token) => Require(Current().ReportWinAsync(), "Win");

        private Task LoseAsync(CancellationToken token)
        {
            if (!Current().ReportLose(LoseReason))
            {
                throw new InvalidOperationException("The level is no longer playing.");
            }

            return Task.CompletedTask;
        }

        private Task PlayAsync(CancellationToken token)
        {
            if (!int.TryParse(_number, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) || number < 1)
            {
                throw new InvalidOperationException($"'{_number}' is not a level number.");
            }

            return GoToAsync(number);
        }

        private Task GoToAsync(int number)
        {
            if (_session() == null)
            {
                throw new InvalidOperationException("No level is being played.");
            }

            if (number < 1)
            {
                throw new InvalidOperationException("This is the first level.");
            }

            return Require(_play(number), $"Level {number}");
        }

        private LevelSession Current() =>
            _session() ?? throw new InvalidOperationException("No level is being played.");

        private static async Task Require(Task<bool> action, string label)
        {
            if (!await action)
            {
                throw new InvalidOperationException($"{label} is not possible now.");
            }
        }
    }
}
