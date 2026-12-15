# Changelog

## [1.0.0-beta.3]

- Requires core 1.0.0-beta.9 (the pause popup's Retry works while playing), applovin-max and firebase 1.0.0-beta.2.
- Win rewards pay every won attempt, replays included, as soon as the win is saved: pausing and retrying or leaving
  during the win delay keeps the reward.
- A mode's own revive popup resumes or declines through `LevelSession.ReviveAsync` and `DeclineRevive`; a declined
  revive shows the loss. The template has no revive popup; revive stays off by default.

## [1.0.0-beta.2]

- First bundled release over git; includes the mode pause route and the pause popup's Retry.
