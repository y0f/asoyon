// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Asoyon.Editor
{
    // Looks up many links, a few at a time. Everything here runs on the main thread except ask.
    public sealed class AsoLinkJob
    {
        public readonly string Name;
        public readonly int Total;
        public readonly Dictionary<string, AsoLinkAnswer> Answers = new Dictionary<string, AsoLinkAnswer>();

        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private readonly Queue<string> waiting;
        private readonly Func<string, CancellationToken, Task<AsoLinkAnswer>> ask;
        private readonly Action<AsoLinkJob> finished;
        private readonly int atOnce;
        private int asking;

        // finished is called once, also after Stop, so partial results are kept.
        public AsoLinkJob(string name, IEnumerable<string> links, int atOnce, Func<string, CancellationToken, Task<AsoLinkAnswer>> ask, Action<AsoLinkJob> finished)
        {
            Name = name;
            waiting = new Queue<string>(links.Distinct());
            Total = waiting.Count;
            this.ask = ask;
            this.finished = finished;
            this.atOnce = atOnce;
        }

        public void Start()
        {
            Running = true;
            // Held until every worker has started, so fast answers cannot finish the job early.
            asking++;
            for (int i = 0; i < atOnce; i++) Work();
            Leave();
        }

        public bool Running { get; private set; }

        // True after the creator stopped it or a site asked to slow down.
        public bool Stopped { get; private set; }

        public string StopReason { get; private set; } = "";

        public int Done
        {
            get { return Answers.Count; }
        }

        public void Stop()
        {
            if (!Running) return;
            Stopped = true;
            stop.Cancel();
            Finish();
        }

        private async void Work()
        {
            asking++;
            while (Running && waiting.Count > 0)
            {
                string link = waiting.Dequeue();
                AsoLinkAnswer answer;
                try
                {
                    answer = await ask(link, stop.Token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    answer = AsoLinkAnswer.Unknown("This link could not be looked at: " + e.Message);
                }
                if (!Running) break;
                Answers[link] = answer;
                if (!answer.SlowDown) continue;
                StopReason = answer.Message;
                Stop();
            }
            Leave();
        }

        private void Leave()
        {
            asking--;
            if (asking == 0 && Running) Finish();
        }

        private void Finish()
        {
            Running = false;
            finished(this);
        }
    }
}
