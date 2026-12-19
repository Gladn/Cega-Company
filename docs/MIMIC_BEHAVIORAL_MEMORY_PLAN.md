# Mimic behavioral memory — completion plan

Status: implementation pending; draft PR, not runtime verified.

## Scope
- Verify donor profile retention after death; freeze observation and prevent identity reuse across reconnects or rounds.
- Complete profile-driven action selection and Pause, Crouch, Glance, Toward execution using existing AI ownership/arbitration and networking mechanisms.
- Preserve combat priority, restore owned state on interruption, validate NavMesh destinations, bound storage and cleanup. Do not enable ApplyRoutes by default or alter unrelated balance.
- Defer Turn, Pace and Sequence.

## Acceptance criteria
- Host ID 0, reconnect identity reuse, donor death, distinct profiles, all four actions, foreign ownership/stop, attack interruption, crouch restoration, invalid navigation, replication, profile caps and round cleanup.
- Diagnostics distinguish selection, application, rejection, readback and release; correlate operations without exposing personal data or raw routes.
- Inspect repository instructions and existing implementation before modifying code. Run available builds and fixtures; record actual results. Gameplay verification remains pending until evidence is collected.
