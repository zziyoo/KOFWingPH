# Q409: source-owned neutral hold graph (proof only)

This is a source-bank ownership predicate, not the round contact host. It does not enable a new move or change any existing simulation path.

The receiver must be a reachable A/H/N body with zero header velocity, exactly four ordered sites: Time=0 VelSet(0,0), Time=0 PosSet(Y=0), Time=0 ChangeAnim2 with finite non-attacking authored AIR, and AnimTime=0 SelfState(0,ctrl=1). Hurt boxes need not be absent. All sites must be non-persistent overrides (normal persistence 1), with no call indirection or hitpause execution.

The initial grounded S,HA capture is zero damage and zero numhits with source-authored owner transfer, no p1 state transfer, zero velocities, then exactly one MoveHit=1 ChangeState to an own S/A body containing a target bind and a HitDef that returns to the same foreign receiver. The predicate does not certify the later hits or target binding transaction.

Native counter distinction (pinned engine 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0, char.go): receivedHits and hitCount add numhits, while uniqHitCount increments independently. Thus an initial zero-count capture still generates a real MoveHit; treating it as one combo hit is incorrect.

Verification: 20 C# source-action tests pass, including neutral-hold shape and six capture-continuation cases. Two real source receiver bodies and two real initial routes satisfy the predicate; six independently mutated real source cases refuse count, damage, guard, transfer condition, missing bind and wrong owner. The real initial contact remains explicitly refused by the round host, while near/far whiff routes remain unaffected. No original character assets or compiled source banks are included.
