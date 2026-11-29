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
