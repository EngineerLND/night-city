# SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

## Story block of the fixer window

nc-story-offer-header = Story: {$story} — chapter {$number}
nc-story-offer-choice = Choice: {$choice}

## Story messages

nc-story-chapter-done = {$story}: chapter done. Next step with {$fixers}.
nc-story-chapter-done-wait = {$story}: chapter done. Lie low for a while — you will get word when the next step is ready.
nc-story-chapter-ready = {$story}: {$fixers} has the next step for you.
nc-story-chapter-retry = {$story}: that went wrong. The chapter is still open — try again.
nc-story-chapter-failed-branch = {$story}: that went wrong, and the story takes another turn.
nc-story-ended = {$story}: it is over. This story has nothing more for you.
nc-story-completed = {$story}: the story is finished.

## ncstory command

cmd-ncstory-desc = Shows or changes the story progress of a player's current character.
cmd-ncstory-help = Usage: ncstory <user> | ncstory <user> set <story> <chapter> | ncstory <user> reset <story> | ncstory <user> flag <name> [off]
cmd-ncstory-error-args = Usage: ncstory <user> | set <story> <chapter> | reset <story> | flag <name> [off]
cmd-ncstory-error-no-character = {$username} is not playing a character.
cmd-ncstory-error-not-loaded = The story state of {$username}'s character is not loaded.
cmd-ncstory-error-failed = The change was not applied: unknown story or chapter, or the state is not loaded.
cmd-ncstory-arg-user = <user>
cmd-ncstory-arg-story = <story>
cmd-ncstory-arg-chapter = <chapter>

## Test story: The Quiet Shard

nc-story-quiet-shard-name = The Quiet Shard
nc-story-quiet-shard-desc = Jay wants to know what the Valentinos are hiding. Somebody else wants it too.
nc-story-quiet-shard-chapter-scout = Chapter: Eyes on the street
nc-story-quiet-shard-chapter-shard = Chapter: The shard
nc-story-quiet-shard-chapter-truce = Chapter: Peace offering
nc-story-quiet-shard-chapter-launder = Chapter: Clean hands

nc-story-quiet-shard-scout = Eyes on the street
nc-story-quiet-shard-scout-desc = Jay: "The Valentinos are moving something and nobody knows what. Walk their ground, three points, look and leave. No shooting — I need them calm."
nc-story-quiet-shard-for-jay = The shard, for Jay
nc-story-quiet-shard-for-jay-desc = Jay: "What you saw fits. They keep their books on a terminal in their place. Crack it, bring me the shard. That shard buys us a truce."
nc-story-quiet-shard-for-insider = The shard, for the Insider
nc-story-quiet-shard-for-insider-desc = Insider: "I hear Jay sent you after a Valentinos shard. I pay more and ask less. Bring it to me instead — Jay never needs to know."
nc-story-quiet-shard-choice-jay = do it Jay's way
nc-story-quiet-shard-choice-insider = sell the shard to the Insider
nc-story-quiet-shard-truce = Peace offering
nc-story-quiet-shard-truce-desc = Jay: "The shard opened the door. Now carry my gift to the Valentinos and keep your hands where they can see them. One wrong move and there is no truce."
nc-story-quiet-shard-launder = Clean hands
nc-story-quiet-shard-launder-desc = Vance: "The Insider's money is too hot to sit on your account. Move it through my shell company before somebody asks where it came from."

nc-story-quiet-shard-ending-truce = The Quiet Shard: the Valentinos took Jay's gift. The street is quiet — for now, thanks to you.
nc-story-quiet-shard-ending-war = The Quiet Shard: the talks fell apart. There will be no truce with the Valentinos.
nc-story-quiet-shard-ending-insider = The Quiet Shard: the money is clean and the Insider is pleased. Jay does not know yet. Yet.
nc-story-quiet-shard-ending-broke = The Quiet Shard: the money never got clean. The Insider's payout is gone, and so is the story.
