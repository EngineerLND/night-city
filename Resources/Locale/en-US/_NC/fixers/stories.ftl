# SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

## Story block of the fixer window

nc-story-offer-header = Story: {$story} — chapter {$number}
nc-story-offer-choice = Choice: {$choice}

## Story messages

nc-story-chapter-done = {$story}: chapter done. Next step with {$fixers} — where to find them is in your job window.
nc-story-chapter-done-wait = {$story}: chapter done. Lie low for a while — your job window shows how long.
nc-story-chapter-ready = {$story}: {$fixers} has the next step for you.
nc-story-chapter-retry = {$story}: that went wrong. The chapter is still open — your job window says where to try again.
nc-story-chapter-failed-branch = {$story}: that went wrong, and the story takes another turn.
nc-story-ended = {$story}: it is over. This story has nothing more for you.
nc-story-completed = {$story}: the story is finished.

## ncstory command

cmd-ncstory-desc = Shows or changes this round's story progress of the team a player's current character is on.
cmd-ncstory-help = Usage: ncstory <user> | ncstory <user> set <story> <chapter> | ncstory <user> reset <story> | ncstory <user> flag <name> [off]
cmd-ncstory-error-args = Usage: ncstory <user> | set <story> <chapter> | reset <story> | flag <name> [off]
cmd-ncstory-error-no-character = {$username} is not playing a character.
cmd-ncstory-error-not-loaded = The story state of {$username}'s character is not loaded.
cmd-ncstory-error-failed = The change was not applied: unknown story or chapter, or the character is not on that story's team this round.
cmd-ncstory-arg-user = <user>
cmd-ncstory-arg-story = <story>
cmd-ncstory-arg-chapter = <chapter>

## Story journal in the job window

nc-story-journal-story = Story: {$story}
nc-story-journal-chapter = Chapter {$number}: {$title}
nc-story-journal-chapter-untitled = Chapter {$number}
nc-story-journal-working = Do the job you took — its details are below.
nc-story-journal-waiting = Lie low. The next step is not ready yet; you will get word.
nc-story-journal-wait-time = Next step in about {$time}
nc-story-journal-call = Keep your phone close: a fixer is about to call with the next job.
nc-story-journal-call-busy = A fixer will call with the next job once you finish the one you are on.
nc-story-journal-meeting = Go and see {$fixer}: {$place}.
nc-story-journal-choice = More than one person wants a word with you. Hear them out and decide how to go on:
nc-story-journal-choice-option = • {$fixer}: {$place}.
nc-story-journal-busy = First finish the job you are on, or collect your pay for it.
nc-story-journal-off-duty = This story goes on only while you work for {$employer}.
nc-story-journal-off-duty-unknown = the same employer
nc-story-journal-place = {$district}, {$building}, floor {$floor}
nc-story-journal-place-unknown = somewhere in the city

## Story scenes

nc-story-scene-title = Conversation
nc-story-scene-take = Take the job
nc-story-scene-later = Not now
nc-story-scene-next = Next ▶
nc-story-scene-close = Close
nc-story-scene-progress = {$line}/{$lines}
