# Log harness

Checks the VRChat logs of a test run against what should have happened. It only reads log files. Needs Python 3.11 and no packages.

```
python Tools/harness/harness.py watch Tools/harness/scenarios/04-skip-race.toml
python Tools/harness/harness.py check Tools/harness/scenarios/15-http-quest.toml pc.txt quest.txt
python Tools/harness/harness.py dump --clients 3 --grep "AUTH\.|MEDIA\."
```

- `watch` follows the logs of every client on this PC while you run the scenario.
- `check` judges finished logs, one file per client. A capture of `adb logcat` from a Quest works too.
- `dump` prints the lines of all clients as one timeline.

It exits with 0 when the scenario passed, 1 when it failed, and 2 when the arguments are wrong.

## Run a scenario

1. Open `Assets/AsoyonDev/TestWorld/AsoyonTestWorld.unity` and upload it privately, or use **Build & Test** with several clients.
2. Start `watch` with a file from `scenarios`. It prints the steps.
3. In the world, press **Begin** on the board with the same number, follow the steps and press **End**.

## Scenarios

A scenario is a TOML file with a list of steps. A step names a log code, the clients that must write it, how often and in what time. `asoharness/codes.toml` lists every code. The files in `scenarios` are the examples.

The logs in `tests/logs` come from the simulator. After a change to the log format, write them again by running `AsoDiagnosticsTests` with `ASO_WRITE_LOGS=1`.
