# Private development workflow

Open a pull request for each game source update or compile revision. Describe the changes, revision, platforms,
compile result and targeted checks. Use a draft while work is in progress and update it as tests finish.
Retain failed compile and test evidence in the development workspace.
Keep the commits and PR notes local until both imported routes open and drive. Publish the queued compile PRs
after that playtest gate passes.

Launch every Codex helper explicitly on gpt-6.2-sol. The main chat uses the user's selected model.

Keep third-party game content, user saves, credentials, signing material and builds outside Git.
Follow the separate release checklist for a completed numbered build, and confirm both imported routes run
before promoting a candidate for playtesting.
