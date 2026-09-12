# HBS published-map integration tests

These tests exercise the real HBS registry consumer and `NpcDataMessage`
encoder without starting the game server. The fixture copies only the required
CSV files into a unique temporary `Gamefiles` tree and removes that tree after
the test process finishes.

Run the hardened Docker wrapper from the sibling editor repository:

```bash
cd /home/uni/Documents/cuda/workspace/boom-map-editor
./hbs-consumer-smoke.sh
```

The wrapper separates package restore from execution. Build and test execution
have Docker networking disabled; execution additionally uses a read-only
source mount, drops Linux capabilities, and enables `no-new-privileges`.

The suite currently verifies:

- valid revision-1 activation for `community-small-a` / tile `1024`;
- published level JSON and NPC ID `17000005` in real Scout and Attack packets;
- the Attack state transition;
- exclusion of explicit legacy level/NPC overrides;
- retention of revision 1 after a revision-2 artifact-hash failure; and
- safe banner output when HBS runs without an interactive terminal.

Passing this suite is a preflight gate. A private staging HBS instance and the
matched 1017 client are still required to test rendering, collisions,
objectives, destruction, and battle completion.
