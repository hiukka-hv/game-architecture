using System;
using System.Collections.Generic;
using System.Linq;
using UnityArchitect.Platforms.Unity.Automation.Editor;
using UnityEngine;

namespace Game.Editor
{
    internal sealed class GameCreateCommand : IUnityAutomationCommand
    {
        public string Name => "game.create";

        public UnityAutomationCommandResult Execute(string argumentsJson)
        {
            Arguments arguments = JsonUtility.FromJson<Arguments>(argumentsJson);
            List<GameContentSample> samples = GameContentSamples.Find();
            if (arguments.status)
            {
                return UnityAutomationCommandResult.Pass(GameCreator.IsPending ? "Not finished yet." : "Nothing pending.",
                    Describe(samples));
            }

            string problem = GameCreator.FindProblem(arguments.game, arguments.example, samples);
            if (problem != null)
            {
                return UnityAutomationCommandResult.Fail(problem, Describe(samples));
            }

            GameCreator.Create(arguments.game, arguments.example, samples);
            return UnityAutomationCommandResult.Pass("Content copied; run again with status for the result.",
                Describe(samples));
        }

        private static string Describe(IEnumerable<GameContentSample> samples)
        {
            return JsonUtility.ToJson(new Output
            {
                examples = samples.Where(sample => sample.IsExample).Select(sample => sample.Name).ToList(),
                report = GameCreator.Report.Split('\n').ToList(),
            });
        }

        [Serializable]
        private sealed class Arguments
        {
            public string game;
            public string example;
            public bool status;
        }

        [Serializable]
        private sealed class Output
        {
            public List<string> examples;
            public List<string> report;
        }
    }
}
