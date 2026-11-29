# Voice line data: speaker, text (exactly as in code), direction, tagged (ElevenLabs v3), tier, src (file to verify against).
$R = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path.TrimEnd('\') + '\'
$CH1 = $R + 'Runtime\Game\Story\ChapterOne.cs'
$INTRO = $R + 'Runtime\Game\Story\IntroCutscene.cs'
$END = $R + 'Runtime\Game\Story\DemoEnding.cs'
$ORGAN = $R + 'Runtime\Game\World\SilentOrgan.cs'
$CREW = $R + 'Editor\PrototypeSceneBuilder.Story.cs'
$CAST = $R + 'Editor\PrototypeSceneBuilder.Cast.cs'
$PEOPLE = $R + 'Editor\PrototypeSceneBuilder.People.cs'
$MAESTRO = $R + 'Runtime\Game\Combat\MaestroBoss.cs'
$MORA = $R + 'Runtime\Game\World\Moralith.cs'
$MOVES = $R + 'Runtime\Game\Player\AbilityMoves.cs'
$RIME = $R + 'Runtime\Game\World\Rimewing.cs'
$NEVE = $R + 'Runtime\Game\World\Neve.cs'
$PURR = $R + 'Runtime\Game\World\PurrStarfall.cs'

function L($tier, $speaker, $src, $context, $text, $direction, $tagged) {
    [pscustomobject]@{ tier = $tier; speaker = $speaker; src = $src; context = $context; text = $text; direction = $direction; tagged = $tagged }
}

$N = 'Narrator'; $M = 'Marigold'; $T = 'Old Teodor'; $P = 'Pip'; $C = 'Captain Isolde Brine'
$lines = @(
# ---------------------------------------------------------------- Narration (intro: shown as "The Singing Stone")
L 1 $N $INTRO 'intro 1/6' "Listen... Long ago, every heart on this island held a song." `
  'Hushed, intimate opening of a fairy tale; slow, warm, a held breath after "Listen".' `
  "[softly] Listen... [pause] Long ago, every heart on this island held a song."
L 1 $N $INTRO 'intro 2/6' "The wind, the waves and the people kept one rhythm, and the island shone with colour." `
  'Warm, lilting, a little wonder; let "shone with colour" glow.' `
  "[warmly] The wind, the waves and the people kept one rhythm, and the island shone with colour."
L 1 $N $INTRO 'intro 3/6' "Then a silence came in from the sea." `
  'Darker turn; lower, slower, ominous.' `
  "[ominous] [slowly] Then a silence came in from the sea."
L 1 $N $INTRO 'intro 4/6' "It swallowed every song. The colour drained away, and the people stood still and grey." `
  'Sorrowful, heavy, measured; trail off on "grey".' `
  "[sadly] It swallowed every song. The colour drained away... and the people stood still and grey."
L 1 $N $INTRO 'intro 5/6' "But one song is left. Wake up, Asa. The Helix still hums in your hands." `
  'Hope rising; "Wake up, Asa" tender but urgent.' `
  "[hopeful] But one song is left. [softly] Wake up, Asa. The Helix still hums in your hands."
L 1 $N $INTRO 'intro 6/6' "Come and find me, the Singing Stone. Answer my song, and bring the music home." `
  'The Stone itself calling; resolute, inviting, a gentle swell to the end.' `
  "[warmly] Come and find me, the Singing Stone. [determined] Answer my song, and bring the music home."
# ---------------------------------------------------------------- Narration (ending, story beats)
L 1 $N $END 'ending 1/3' "And so the silence broke... not with a battle cry, but with a song." `
  'Epilogue; quiet triumph, smile in the voice, pause before "not".' `
  "[softly] And so the silence broke... [pause] not with a battle cry, but with a song."
L 1 $N $END 'ending 2/3' "The wind remembered its rhythm. The waves remembered their voices. And every heart on the island began to sing again." `
  'Building, joyful, cinematic swell to "sing again".' `
  "[warmly] The wind remembered its rhythm. The waves remembered their voices. [joyful] And every heart on the island began to sing again."
L 1 $N $END 'ending 3/3' "But the sea is wide. And somewhere beyond the horizon, other songs are still waiting to be found." `
  'Sequel hook; hushed mystery, slow, leave it hanging.' `
  "[mysteriously] But the sea is wide. [pause] And somewhere beyond the horizon, other songs are still waiting to be found."
L 1 $N $CH1 'sail-off fallback' "The Merry Refrain sets sail for the Hush Fortress..." `
  'Adventure begins; bold, a little foreboding.' `
  "[dramatically] The Merry Refrain sets sail for the Hush Fortress..."
L 1 $N $CH1 'to be continued' "To be continued: the Hush Fortress." `
  'Trailer-style sign-off; confident, a beat before the name.' `
  "To be continued... [pause] the Hush Fortress."
L 1 $N $ORGAN 'Silent Organ approach' "The Silent Organ... the Maestro's lair. Its pipes breathe out the stolen songs as grey silence." `
  'Dread; low, slow, almost whispered at "lair".' `
  "[ominous] The Silent Organ... [whispers] the Maestro's lair. [slowly] Its pipes breathe out the stolen songs as grey silence."

# ---------------------------------------------------------------- Marigold (Chapter One)
L 1 $M $CH1 'morning, first talk' "Asa! There you are, sleepyhead. Did you hear it last night? Not a whisper. Even the gulls held their tongues." `
  'Warm, fussing, chatty; a worried edge under the cheer.' `
  "[warmly] Asa! There you are, sleepyhead. [worried] Did you hear it last night? Not a whisper. Even the gulls held their tongues."
L 1 $M $CH1 'morning, first talk' "And now my dough won't rise. It needs a pinch of sea-salt and a song, and I'm out of both." `
  'Rueful, comic exasperation.' `
  "[sighs] And now my dough won't rise. It needs a pinch of sea-salt and a song, and I'm out of both."
L 1 $M $CH1 'morning, first talk' "Be a dear and fetch me three pots of sea-salt from the crates by the east dock? Three, mind. I'll have something warm for you." `
  'Coaxing, motherly; mock-stern on "Three, mind".' `
  "Be a dear and fetch me three pots of sea-salt from the crates by the east dock? Three, mind. [warmly] I'll have something warm for you."
L 1 $M $CH1 'salt delivered' "Oh, you angel! Three pots, and not a grain spilled." `
  'Delighted, bubbly.' `
  "[delighted] Oh, you angel! Three pots, and not a grain spilled."
L 1 $M $CH1 'salt delivered' "Here - a warm roll for the road. Heroes run on bread, you know." `
  'Fond, matter-of-fact wisdom.' `
  "[warmly] Here - a warm roll for the road. Heroes run on bread, you know."
L 1 $M $CH1 'after errand' "Off you go, dear. And see if old Teodor's found that net of his - he's been grumbling all morning." `
  'Gossipy, amused.' `
  "Off you go, dear. [chuckles] And see if old Teodor's found that net of his - he's been grumbling all morning."
L 1 $M $CH1 'training stage' "Teodor's out at his training ground. Mind he doesn't make you do push-ups." `
  'Teasing.' `
  "Teodor's out at his training ground. [teasing] Mind he doesn't make you do push-ups."
L 1 $M $CH1 'lookout stage' "Pip's been up that tower since sunrise. Tell him to come down for a roll, would you?" `
  'Affectionate, mildly exasperated.' `
  "Pip's been up that tower since sunrise. Tell him to come down for a roll, would you?"
L 1 $M $CH1 'rescue stage' "Please, Asa... bring our Pip home. I'll keep the oven warm." `
  'Tearful, brave, quiet.' `
  "[trembling voice] Please, Asa... bring our Pip home. [softly] I'll keep the oven warm."
L 1 $M $CH1 'sailors stage' "Sailors! Singing ones! I've not heard a shanty since I was a girl." `
  'Giddy, nostalgic joy.' `
  "[excited] Sailors! Singing ones! [laughs softly] I've not heard a shanty since I was a girl."
L 1 $M $CH1 'sailors stage' "Bring them up for bread before you go, dear. Singers are always hungry." `
  'Warm, knowing.' `
  "Bring them up for bread before you go, dear. Singers are always hungry."
L 1 $M $CH1 'abduction cutscene' "Pip! Oh, mercy, mercy - they've carried him off north!" `
  'Panic, near tears, shouted.' `
  "[shouting] Pip! [crying] Oh, mercy, mercy - they've carried him off north!"

# ---------------------------------------------------------------- Old Teodor (Chapter One)
L 1 $T $CH1 'morning, first talk' "Morning, Asa. You've a look on you like you slept on a pinecone." `
  'Gruff, dry humour, kind underneath.' `
  "[gruffly] Morning, Asa. [chuckles] You've a look on you like you slept on a pinecone."
L 1 $T $CH1 'net returned' "My net! Not a knot out of place. You've sharp eyes, Asa." `
  'Gruff delight, proud.' `
  "[pleased] My net! Not a knot out of place. You've sharp eyes, Asa."
L 1 $T $CH1 'net returned' "Tell you what. When you've helped the others, come and find me. Time you learned to swing that staff properly." `
  'Conspiratorial mentor; a promise.' `
  "Tell you what. When you've helped the others, come and find me. Time you learned to swing that staff properly."
L 1 $T $CH1 'after errand' "See to the others first, then come and find me. We've training to do." `
  'Patient, firm.' `
  "See to the others first, then come and find me. We've training to do."
L 1 $T $CH1 'training, before intro' "There you are! Come into the ring, Asa." `
  'Hearty call across a field.' `
  "[calling out] There you are! Come into the ring, Asa."
L 1 $T $CH1 'training intro' "There you are. Welcome to my old training ground. Built it with my own two hands, back when they were younger hands." `
  'Proud, nostalgic, a wry chuckle at the end.' `
  "There you are. Welcome to my old training ground. Built it with my own two hands... [chuckles] back when they were younger hands."
L 1 $T $CH1 'training intro' "That staff you've carried since you were knee-high? It was mine, once. Carved from driftwood the year the Singing Stone first hummed." `
  'Softer, reverent memory.' `
  "[softly] That staff you've carried since you were knee-high? It was mine, once. Carved from driftwood the year the Singing Stone first hummed."
L 1 $T $CH1 'training intro' "A staff's not for hurting, Asa. It's for keeping time. Let's see if you can keep it." `
  'Wise mentor line; slow, weighty, then a challenge.' `
  "[slowly] A staff's not for hurting, Asa. It's for keeping time. [encouraging] Let's see if you can keep it."
L 1 $T $CH1 'training step 1' "Swing on the beat and the staff bites deeper. Listen for the drum in your chest." `
  'Coaching, rhythmic delivery.' `
  "Swing on the beat and the staff bites deeper. Listen for the drum in your chest."
L 1 $T $CH1 'training step 2' "Stand in its path, by the frame. Don't flinch. A parry's just a swing with good timing." `
  'Steady, reassuring drill instructor.' `
  "Stand in its path, by the frame. [firmly] Don't flinch. A parry's just a swing with good timing."
L 1 $T $CH1 'training step 3' "Let it go on the beat and it'll sing. Give that totem a proper whirl." `
  'Encouraging, playful.' `
  "Let it go on the beat and it'll sing. Give that totem a proper whirl."
L 1 $T $CH1 'training praise (HUD)' "Ha! That's the rhythm." `
  'Short delighted bark.' `
  "[laughs] Ha! That's the rhythm."
L 1 $T $CH1 'training praise (HUD)' "Now THAT'S a parry." `
  'Impressed, emphatic.' `
  "[impressed] Now THAT'S a parry."
L 1 $T $CH1 'staff ceremony' "Ha! Now that's how my old staff used to sound." `
  'Joyful, moved.' `
  "[laughs] Ha! Now that's how my old staff used to sound."
L 1 $T $CH1 'staff ceremony' "It's yours, Asa. Properly yours, from today. Teodor's staff, keeper of the island's time." `
  'Ceremonial, emotional, slow.' `
  "[emotional] It's yours, Asa. Properly yours, from today. [slowly] Teodor's staff, keeper of the island's time."
L 1 $T $CH1 'staff ceremony' "Now go and tell Pip, before he bursts. He's been up that tower all morning, watching the sea." `
  'Back to gruff warmth, amused.' `
  "[chuckles] Now go and tell Pip, before he bursts. He's been up that tower all morning, watching the sea."
L 1 $T $CH1 'lookout stage' "Go on, Pip's waiting for you up the tower. That boy's got more bounce than a herring in a bucket." `
  'Fond grumble.' `
  "Go on, Pip's waiting for you up the tower. That boy's got more bounce than a herring in a bucket."
L 1 $T $CH1 'rescue stage' "Bring him home, Asa. The north woods, past the meadow." `
  'Grave, quiet plea.' `
  "[quietly] Bring him home, Asa. The north woods, past the meadow."
L 1 $T $CH1 'sailors stage' "Sailors at my dock, singing like the old days. A singing ship's a lucky ship, Asa." `
  'Wistful, cheered.' `
  "Sailors at my dock, singing like the old days. [warmly] A singing ship's a lucky ship, Asa."
L 1 $T $CH1 'sailors stage' "If they're heading where I think they're heading... you take that staff with you." `
  'Serious, protective.' `
  "[seriously] If they're heading where I think they're heading... you take that staff with you."
L 1 $T $CH1 'abduction cutscene' "The north woods... where the grey thing kneels." `
  'Shaken, low, dread.' `
  "[shaken] The north woods... where the grey thing kneels."
L 1 $T $CH1 'abduction cutscene' "My old legs won't get me there in time. Asa - you've the staff. Bring my grandson home." `
  'Desperate, breaking, then resolute.' `
  "[desperate] My old legs won't get me there in time. [pause] Asa - you've the staff. [firmly] Bring my grandson home."

# ---------------------------------------------------------------- Pip (Chapter One)
L 1 $P $CH1 'morning, first talk' "Asa! Asa! You're awake! I've been awake for HOURS." `
  'Bouncing-off-the-walls excited kid.' `
  "[excited] Asa! Asa! You're awake! I've been awake for HOURS."
L 1 $P $CH1 'morning, first talk' "Come up the lookout tower with me! You can see the whole sea from the top, and I found a gull feather up there. It's mine now." `
  'Breathless enthusiasm, possessive on the last bit.' `
  "Come up the lookout tower with me! You can see the whole sea from the top, and I found a gull feather up there. [proudly] It's mine now."
L 1 $P $CH1 'morning, first talk' "Race you! Climb the ladder - I'll be at the top!" `
  'Cheeky challenge, running off.' `
  "[mischievously] Race you! Climb the ladder - I'll be at the top!"
L 1 $P $CH1 'tower errand' "Come on, slowpoke! Climb the ladder!" `
  'Teasing, shouting down.' `
  "[shouting] Come on, slowpoke! Climb the ladder!"
L 1 $P $CH1 'after tower' "I'm keeping watch. Nothing gets past Lookout Pip!" `
  'Puffed-up importance.' `
  "[proudly] I'm keeping watch. Nothing gets past Lookout Pip!"
L 1 $P $CH1 'tower top' "You made it! Took you long enough. Look - you can see the WHOLE island from up here!" `
  'Triumphant, awed.' `
  "[excited] You made it! Took you long enough. Look - you can see the WHOLE island from up here!"
L 1 $P $CH1 'tower top' "That's Grandpa's training ground, where he smacks straw men with a stick. And way up north, the dark woods. Mum says never go there." `
  'Tour guide, then a spooky whisper.' `
  "That's Grandpa's training ground, where he smacks straw men with a stick. [whispers] And way up north, the dark woods. Mum says never go there."
L 1 $P $CH1 'tower top' "The sea looks funny today, though. All flat and quiet. Like it's holding its breath." `
  'Uneasy, curious, quieter.' `
  "[curious] The sea looks funny today, though. All flat and quiet. [softly] Like it's holding its breath."
L 1 $P $CH1 'tower top' "Here. This gull feather's for you. ...No, wait, I'm keeping it. You can look at it." `
  'Generous, then changes his mind; comic timing.' `
  "Here. This gull feather's for you. [pause] ...No, wait, I'm keeping it. [giggles] You can look at it."
L 1 $P $CH1 'training stage' "Grandpa's waiting at the training ground! Whack a dummy for me!" `
  'Cheering.' `
  "[excited] Grandpa's waiting at the training ground! Whack a dummy for me!"
L 1 $P $CH1 'lookout stage' "Asa! Come up here, quick! Something's wrong with the sea!" `
  'Alarmed, calling down.' `
  "[shouting] Asa! Come up here, quick! [nervous] Something's wrong with the sea!"
L 1 $P $CH1 'abduction cutscene' "Asa! Up here, quick! Look at the sea - it's gone all flat and grey..." `
  'Scared, urgent.' `
  "[nervous] Asa! Up here, quick! Look at the sea - it's gone all flat and grey..."
L 1 $P $CH1 'abduction cutscene' "And it's getting quieter. Can you hear it? It's like everything's holding its breath." `
  'Frightened whisper.' `
  "[whispers] And it's getting quieter. Can you hear it? It's like everything's holding its breath."
L 1 $P $CH1 'abduction cutscene' "ASAAA! HELP! Let go of me! LET GO!" `
  'Terrified screaming, struggling.' `
  "[screaming] ASAAA! HELP! Let go of me! LET GO!"
L 1 $P $CH1 'caged, muffled (caption)' "Asa...? Is that you?" `
  'Muffled, faint, from inside the cage; hopeful.' `
  "[muffled] [weakly] Asa...? Is that you?"
L 1 $P $CH1 'reunion' "Asa! You came! I knew you'd come. I mean, I hoped. I mostly knew." `
  'Relief, joy, babbling.' `
  "[relieved] Asa! You came! I knew you'd come. [pause] I mean, I hoped. I mostly knew."
L 1 $P $CH1 'reunion' "It was so quiet in there. Like being inside a held breath, forever." `
  'Haunted, small voice.' `
  "[softly] It was so quiet in there. Like being inside a held breath, forever."
L 1 $P $CH1 'reunion' "The wisps kept whispering about a fortress... a Hush Fortress, out past the sea stacks. They said they were taking the songs there." `
  'Conspiratorial, important news.' `
  "[whispers] The wisps kept whispering about a fortress... a Hush Fortress, out past the sea stacks. They said they were taking the songs there."
L 1 $P $CH1 'reunion' "And they took mine, Asa. I tried to hum just now and... nothing. Not one note." `
  'Heartbroken, trying not to cry.' `
  "[sad] And they took mine, Asa. I tried to hum just now and... [trembling voice] nothing. Not one note."
L 1 $P $CH1 'reunion' "...Wait. Do you hear that? Singing! Real singing! It's coming from the east dock!" `
  'Sudden hope, rising to excitement.' `
  "...Wait. [curious] Do you hear that? [excited] Singing! Real singing! It's coming from the east dock!"
L 1 $P $CH1 'sailors stage' "I can't hum anymore, Asa. I try, and nothing comes out. Like my song fell out of my pocket." `
  'Quiet sadness.' `
  "[sad] I can't hum anymore, Asa. I try, and nothing comes out. Like my song fell out of my pocket."
L 1 $P $CH1 'sailors stage' "The sailors know where songs go. Go and talk to them! I'll keep watch. From the ground. Mostly." `
  'Brave face, comic hedge at the end.' `
  "The sailors know where songs go. Go and talk to them! I'll keep watch. [pause] From the ground. Mostly."

# ---------------------------------------------------------------- Captain Isolde Brine
L 1 $C $CREW 'before meeting' "Ahoy! Give us a moment, friend - it's rude to stop a shanty halfway." `
  'Bold, cheerful, mid-song.' `
  "[cheerfully] Ahoy! Give us a moment, friend - it's rude to stop a shanty halfway."
L 1 $C $CH1 'meet the crew' "Ahoy, the island! Well now. A youngster with a staff, and an island that's lost its voice. We heard your Warden sing clear across the water." `
  'Commanding, salty, appraising; big entrance.' `
  "[booming] Ahoy, the island! [amused] Well now. A youngster with a staff, and an island that's lost its voice. We heard your Warden sing clear across the water."
L 1 $C $CH1 'meet the crew' "Captain Isolde Brine, of the good ship Merry Refrain. We're the Tidecallers. We sail where the songs have gone quiet, and we sing them back, one shanty at a time." `
  'Proud introduction, a flourish.' `
  "[proudly] Captain Isolde Brine, of the good ship Merry Refrain. We're the Tidecallers. We sail where the songs have gone quiet, and we sing them back, one shanty at a time."
L 1 $C $CH1 'meet the crew' "This silence of yours isn't weather, friend. It rolls out of the Hush Fortress - a grey keep far out at sea, where no gull dares fly." `
  'Grave, storyteller at the rail.' `
  "[seriously] This silence of yours isn't weather, friend. It rolls out of the Hush Fortress - a grey keep far out at sea, where no gull dares fly."
L 1 $C $CH1 'meet the crew' "Those wisps were carrying songs there. Your Pip's song was torn clean out of him and taken to that keep. He'll not hum a note till it's brought home." `
  'Hard truth, controlled anger.' `
  "Those wisps were carrying songs there. [angry] Your Pip's song was torn clean out of him and taken to that keep. He'll not hum a note till it's brought home."
L 1 $C $CH1 'meet the crew' "The Refrain sails on the evening tide. Come with us, Asa, and bring that staff. Talk to me when you're ready to cast off." `
  'Rallying invitation, warm command.' `
  "[determined] The Refrain sails on the evening tide. Come with us, Asa, and bring that staff. Talk to me when you're ready to cast off."
L 1 $C $CH1 'set sail' "The Merry Refrain is ready when you are. Say the word and we cast off for the Hush Fortress." `
  'Steady, ready.' `
  "The Merry Refrain is ready when you are. Say the word and we cast off for the Hush Fortress."
L 1 $C $CH1 'set sail' "All aboard, then! Hold fast to that staff, Asa - and sing if you're scared. Works for us." `
  'Rousing shout, then a wink.' `
  "[shouting] All aboard, then! Hold fast to that staff, Asa - [warmly] and sing if you're scared. Works for us."
L 1 $C $CH1 'after departure' "Steady as she goes, Asa." `
  'Calm captain at the helm.' `
  "[calmly] Steady as she goes, Asa."

# ---------------------------------------------------------------- the rest of the Tidecallers
L 1 'Bosun Tamsin' $CREW 'talk' "Heave and ho, and a song to go! ...Sorry. Habit. We sing everything aboard the Refrain. Breakfast. Bedtime. Arguments." `
  'Belts the first bit (sung), then sheepish, deadpan list.' `
  "[singing] Heave and ho, and a song to go! [clears throat] ...Sorry. Habit. We sing everything aboard the Refrain. Breakfast. Bedtime. Arguments."
L 1 'Bosun Tamsin' $CREW 'talk' "I'm Tamsin, bosun. I keep the beat for the crew on this old drum. Lose the beat at sea and you lose your way - that's what the Captain says." `
  'Hearty, rhythmic, sincere.' `
  "I'm Tamsin, bosun. I keep the beat for the crew on this old drum. Lose the beat at sea and you lose your way - that's what the Captain says."
L 1 'Wick' $CREW 'talk' "Wick. Lookout. I've had my glass on that fortress three nights running." `
  'Laconic, clipped, tired eyes.' `
  "[flatly] Wick. Lookout. I've had my glass on that fortress three nights running."
L 1 'Wick' $CREW 'talk' "Grey walls, no windows, and not a single sound coming out. Even the waves go quiet round it. Gives me the shivers." `
  'Low, spooked.' `
  "[quietly] Grey walls, no windows, and not a single sound coming out. Even the waves go quiet round it. [nervous] Gives me the shivers."
L 1 'Oyo' $CREW 'talk' "Ooh, is that a Helix? The twisty singing one? Can you play it? Play something!" `
  'Hyper, delighted, fast.' `
  "[excited] Ooh, is that a Helix? The twisty singing one? Can you play it? Play something!"
L 1 'Oyo' $CREW 'talk' "When this is all over you're joining our band. I've decided. I'm Oyo, by the way. Squeezebox. Best on the seven seas. Only one on the seven seas, but still." `
  'Bossy-cute, proud, comic self-correction.' `
  "When this is all over you're joining our band. I've decided. I'm Oyo, by the way. Squeezebox. Best on the seven seas. [laughs] Only one on the seven seas, but still."

# ---------------------------------------------------------------- Cast
L 1 'The Sea Elder' $CAST 'talk' "Hrrmm... a small one, carrying a Helix. Sit, sit. The tide is in no hurry, and neither am I." `
  'Ancient, gentle, very slow; amused rumble.' `
  "[slowly] Hrrmm... a small one, carrying a Helix. [warmly] Sit, sit. The tide is in no hurry, and neither am I."
L 1 'The Sea Elder' $CAST 'talk' "Every wave is a note, child. The sea has sung since before the first island rose, and it has never sung the same song twice." `
  'Wise, lulling, like the tide.' `
  "[softly] Every wave is a note, child. The sea has sung since before the first island rose, and it has never sung the same song twice."
L 1 'The Sea Elder' $CAST 'talk' "The hush has stolen the songs of the land, but listen beneath it. Down in the deep currents the old music still hums, where the silence cannot reach." `
  'Hushed secret, conspiratorial.' `
  "The hush has stolen the songs of the land, but listen beneath it. [whispers] Down in the deep currents the old music still hums, where the silence cannot reach."
L 1 'The Sea Elder' $CAST 'talk' "When your own song falters, sing with the tide. The sea always answers one who truly listens." `
  'Benediction; warm, final.' `
  "[warmly] When your own song falters, sing with the tide. The sea always answers one who truly listens."
L 1 'The Song Spirit' $CAST 'appears at the stone' "You heard me... After so long in the silence, someone answered." `
  'Ethereal, astonished, tearful joy, whisper-soft.' `
  "[whispers] You heard me... [emotional] After so long in the silence, someone answered."
L 1 'The Song Spirit' $CAST 'appears at the stone' "I am the voice that sleeps in this stone. Every song on this island once passed through me, and the hush has stolen all but a whisper." `
  'Dreamy, melancholy, floating.' `
  "[softly] I am the voice that sleeps in this stone. Every song on this island once passed through me, and the hush has stolen all but a whisper."
L 1 'The Song Spirit' $CAST 'appears at the stone' "Carry the Helix to the singing places, Asa. Wake each one, and the island will remember its music. I will be listening." `
  'Quest-giving, hopeful, luminous.' `
  "[hopeful] Carry the Helix to the singing places, Asa. Wake each one, and the island will remember its music. [softly] I will be listening."
L 1 'The Maestro' $CAST 'farewell at the jar' "Enjoy your little song, Helix-bearer. Every song must end... and when it does, I will conduct the silence that follows. We shall meet again." `
  'Theatrical, silky menace, condescending; savour "silence".' `
  "[mockingly] Enjoy your little song, Helix-bearer. [menacing] Every song must end... and when it does, I will conduct the silence that follows. [whispers] We shall meet again."
L 1 'The Maestro' $MAESTRO 'boss intro' "So the little Helix-bearer climbs my stair. Listen... do you hear it? Nothing. I gave the world that." `
  'Grand villain monologue; amused, then reverent pride in the silence.' `
  "[amused] So the little Helix-bearer climbs my stair. [whispers] Listen... do you hear it? [pause] Nothing. [proudly] I gave the world that."
L 1 'The Maestro' $MAESTRO 'boss intro' "Every song fades. Every voice cracks, every melody ends. Only silence lasts forever, so I gave the world forever." `
  'Philosophical, building intensity, theatrical.' `
  "[dramatically] Every song fades. Every voice cracks, every melody ends. Only silence lasts forever... so I gave the world forever."
L 1 'The Maestro' $MAESTRO 'boss intro' "Your song is the last one left out there. Very well: I will conduct it to its end and make it my final note." `
  'Cold threat, crescendo to the fight.' `
  "[coldly] Your song is the last one left out there. Very well: [menacing] I will conduct it to its end and make it my final note."
L 1 'The Maestro' $MAESTRO 'defeat' "...so that is what it sounded like." `
  'Broken, wondering, almost tender; barely above a whisper.' `
  "[whispers] [awed] ...so that is what it sounded like."
L 1 'The Moralith' $MORA 'first meeting' "Be still, small singer. Do not fear the deep. I am the Moralith, and I have kept these waters since the first tide learned its song." `
  'Vast, deep, slow sea dragon; calm and kind.' `
  "[deep voice] [slowly] Be still, small singer. Do not fear the deep. I am the Moralith, and I have kept these waters since the first tide learned its song."
L 1 'The Moralith' $MORA 'first meeting' "Beneath your boat the sea is never silent. Whales hum the low notes, the currents carry the high ones, and the coral keeps the time. These are the songs of the deep, and they remember everything." `
  'Wonder, slow rolling cadence.' `
  "[slowly] Beneath your boat the sea is never silent. Whales hum the low notes, the currents carry the high ones, and the coral keeps the time. [reverently] These are the songs of the deep, and they remember everything."
L 1 'The Moralith' $MORA 'first meeting' "But the Maestro has hushed the world above. His silence spreads like ink in water, and even down here I feel the old harmonies thinning." `
  'Grave, troubled.' `
  "[gravely] But the Maestro has hushed the world above. His silence spreads like ink in water, and even down here I feel the old harmonies thinning."
L 1 'The Moralith' $MORA 'first meeting' "So hear the oldest truth I guard: silence can cover a song, but it can never unmake one. Every heart holds a song. Even his." `
  'Key theme line; weighty, a pause before "Even his."' `
  "So hear the oldest truth I guard: silence can cover a song, but it can never unmake one. Every heart holds a song. [pause] Even his."
L 1 'The Moralith' $MORA 'first meeting' "Carry the Helix and listen before you strike. Free what the silence has taken, one heart at a time." `
  'Charge given; firm, gentle.' `
  "Carry the Helix and listen before you strike. Free what the silence has taken, one heart at a time."
L 1 'The Moralith' $MORA 'first meeting' "And when your courage runs low, sail out to the deep water and remember: the sea is still singing for you." `
  'Tender farewell.' `
  "[softly] And when your courage runs low, sail out to the deep water and remember: the sea is still singing for you."
L 1 'The Moralith' $MORA 'again A' "You return, little singer. The deep has been humming of you." `
  'Warm recognition.' `
  "[warmly] You return, little singer. The deep has been humming of you."
L 1 'The Moralith' $MORA 'again A' "Remember: every heart holds a song. The silence only teaches us to listen harder." `
  'Gentle reminder.' `
  "Remember: every heart holds a song. The silence only teaches us to listen harder."
L 1 'The Moralith' $MORA 'again B' "The Maestro conducts a silence, not a song. But no orchestra can play with every instrument shut away." `
  'Thoughtful, a hint of contempt.' `
  "The Maestro conducts a silence, not a song. But no orchestra can play with every instrument shut away."
L 1 'The Moralith' $MORA 'again B' "Find the hearts he has hushed and give them back their voices. That is how the silence ends." `
  'Resolute.' `
  "Find the hearts he has hushed and give them back their voices. [firmly] That is how the silence ends."
L 1 'The Moralith' $MORA 'again C' "Listen... can you hear it under the waves? The songs of the deep are older than the Maestro, and they will outlast him." `
  'Hushed, then proud and certain.' `
  "[whispers] Listen... can you hear it under the waves? [deep voice] The songs of the deep are older than the Maestro, and they will outlast him."
L 1 'The Moralith' $MORA 'again C' "Go on, singer. The tide is with you." `
  'Blessing, soft.' `
  "[softly] Go on, singer. The tide is with you."

# ---------------------------------------------------------------- Tier 2: move lessons (lines without button tokens)
L 2 $P $MOVES 'lesson: Echo Leap' "Hey, Asa! Wanna know my secret? I figured it out up the tower, listening to the wind go round and round." `
  'Conspiratorial excited kid.' `
  "[whispers] Hey, Asa! Wanna know my secret? [excited] I figured it out up the tower, listening to the wind go round and round."
L 2 $P $MOVES 'lesson: Echo Leap' "When you jump, the air hums. Mmmmmm. Hear it? If you jump again right on the hum, you bounce off it! Like a step made of music!" `
  'Demonstrates the hum, wide-eyed wonder.' `
  "When you jump, the air hums. [humming] Mmmmmm. Hear it? [excited] If you jump again right on the hum, you bounce off it! Like a step made of music!"
L 2 $M $MOVES 'lesson: Rolling Leap' "Oh, and Asa - before you dash off. You're forever tumbling about like a dropped loaf, aren't you?" `
  'Teasing, fond.' `
  "Oh, and Asa - before you dash off. [teasing] You're forever tumbling about like a dropped loaf, aren't you?"
L 2 $M $MOVES 'lesson: Rolling Leap' "When I was a girl I won the harbour-gap race three summers running. The trick is to roll, then spring up out of the roll before it's done." `
  'Proud reminiscence.' `
  "[proudly] When I was a girl I won the harbour-gap race three summers running. The trick is to roll, then spring up out of the roll before it's done."
L 2 $T $MOVES 'lesson: Wall Kick' "Hold on, Asa. There's one thing I didn't show you in the ring." `
  'Calls her back, mentor.' `
  "Hold on, Asa. There's one thing I didn't show you in the ring."
L 2 $T $MOVES 'lesson: Wall Kick' "When I was your age the cliffs of this island were my training ground. A wall's only a floor that's standing up. Use it." `
  'Nostalgic, folksy wisdom.' `
  "When I was your age the cliffs of this island were my training ground. [chuckles] A wall's only a floor that's standing up. Use it."
L 2 'Bosun Tamsin' $MOVES 'lesson: Tempo Dash' "Hold up, little drummer. You've got rhythm in those feet - I saw you hop off the jetty. Want a sailor's trick?" `
  'Jovial, conspiratorial.' `
  "Hold up, little drummer. You've got rhythm in those feet - I saw you hop off the jetty. Want a sailor's trick?"
L 2 'Bosun Tamsin' $MOVES 'lesson: Tempo Dash' "When the deck lurches under you, you don't fall. You hit the beat and move. Ba-DUM! Quick as that." `
  'Rhythmic, punchy "Ba-DUM".' `
  "When the deck lurches under you, you don't fall. You hit the beat and move. [excited] Ba-DUM! Quick as that."
L 2 'Wick' $MOVES 'lesson: Cloak Glide' "Psst. That cloak of yours. Saw it flap in the wind when you came down the dock. Good cloth, that." `
  'Sidelong whisper, dry.' `
  "[whispers] Psst. That cloak of yours. Saw it flap in the wind when you came down the dock. Good cloth, that."
L 2 'Wick' $MOVES 'lesson: Cloak Glide' "I fall out of the crow's nest twice a week. Never hurt myself once. Know why? I spread my coat and the wind catches me, soft as a gull." `
  'Deadpan confession, a touch proud.' `
  "[flatly] I fall out of the crow's nest twice a week. Never hurt myself once. Know why? I spread my coat and the wind catches me, soft as a gull."
L 2 'The Sea Elder' $MOVES 'lesson: Tide Rush' "Hrrmm. And you, little one... you swim like a pebble. All splash, no current." `
  'Amused, ancient chuckle.' `
  "[chuckles] Hrrmm. And you, little one... you swim like a pebble. All splash, no current."
L 2 'The Sea Elder' $MOVES 'lesson: Tide Rush' "The tide does not push. It gathers... and then it rushes. Let the old sea teach your limbs its breath." `
  'Slow, swelling like a wave.' `
  "[slowly] The tide does not push. It gathers... and then it rushes. Let the old sea teach your limbs its breath."

# ---------------------------------------------------------------- Tier 3: builder default villager lines (replaced by Chapter One while it runs) and runtime variants
L 3 $T $PEOPLE 'default lines' "Ahoy, young Asa. Forty years I've fished these waters, and I've never once heard 'em go this quiet." `
  'Gruff, uneasy.' "Ahoy, young Asa. Forty years I've fished these waters, and I've never once heard 'em go this quiet."
L 3 $T $PEOPLE 'default lines' "Mind, a sail's no use if the wind's against you. Play the Song of Breath on that Helix of yours - G A C, C A G - and the wind will swing round to fill her." `
  'Mentor tip; spell the notes slowly.' "Mind, a sail's no use if the wind's against you. Play the Song of Breath on that Helix of yours - [slowly] G A C, C A G - and the wind will swing round to fill her."
L 3 $T $PEOPLE 'after stone' "Did you hear that? The old stone up the hill is humming again. Gave me goosebumps right through my shawl." `
  'Moved, amazed.' "[amazed] Did you hear that? The old stone up the hill is humming again. Gave me goosebumps right through my shawl."
L 3 $T $PEOPLE 'after stone' "If a stone can remember its song, maybe the sea can too. Take the boat out, Asa. Bring an old man back a tune." `
  'Hopeful, tender.' "If a stone can remember its song, maybe the sea can too. Take the boat out, Asa. [warmly] Bring an old man back a tune."
L 3 $T $PEOPLE 'after stone' "And don't forget: G A C, C A G. Wind at your back, or you're rowing with your hands." `
  'Wry reminder.' "And don't forget: G A C, C A G. [chuckles] Wind at your back, or you're rowing with your hands."
L 3 $T $PEOPLE 'after warden' "They say the Grey Warden's kneeling in the north clearing, singing like a ship's bell. Never thought I'd live to hear it." `
  'Emotional wonder.' "They say the Grey Warden's kneeling in the north clearing, singing like a ship's bell. [emotional] Never thought I'd live to hear it."
L 3 $P $PEOPLE 'default lines' "Asa! Asa! Did you see the wisps? Floaty grey things that spit little balls of quiet at you!" `
  'Excited storytelling.' "[excited] Asa! Asa! Did you see the wisps? Floaty grey things that spit little balls of quiet at you!"
L 3 $P $PEOPLE 'default lines' "Grandpa Teodor says the Singing Stone up the hill hums half a tune, and you have to sing the other half back. A goes with T, C goes with G. I think." `
  'Earnest, unsure ending.' "Grandpa Teodor says the Singing Stone up the hill hums half a tune, and you have to sing the other half back. A goes with T, C goes with G. [unsure] I think."
L 3 $P $PEOPLE 'after stone' "The stone sang back! I heard it all the way down here! Teach me, teach me, teach me!" `
  'Jumping with joy.' "[excited] The stone sang back! I heard it all the way down here! Teach me, teach me, teach me!"
L 3 $P $PEOPLE 'after stone' "I'm practising the wind one: G A C, C A G. My hair stands up even more when the wind sings. Teodor says it's listening." `
  'Proud practice.' "I'm practising the wind one: G A C, C A G. My hair stands up even more when the wind sings. Teodor says it's listening."
L 3 $P $PEOPLE 'after stone' "The wisps are still grumpy, though. Remember, hit their quiet-balls back on the beat. WHOOSH!" `
  'Coaching, big WHOOSH.' "The wisps are still grumpy, though. Remember, hit their quiet-balls back on the beat. [excited] WHOOSH!"
L 3 $P $PEOPLE 'after warden' "You beat the big grey stone guy?! No way. NO WAY. You're the bravest person on the whole island. Except me. I'm second." `
  'Disbelief to hero worship, comic.' "[gasps] You beat the big grey stone guy?! No way. NO WAY. You're the bravest person on the whole island. [pause] Except me. I'm second."
L 3 $P $PEOPLE 'after warden' "When I grow up I'm gonna carry a Helix too. I've been practising my sword face. Grrrr! ...Was that scary?" `
  'Cute growl, then unsure.' "When I grow up I'm gonna carry a Helix too. I've been practising my sword face. [growls] Grrrr! [pause] ...Was that scary?"
L 3 $M $PEOPLE 'default lines' "Oh, Asa, dear! Come here, let me look at you. Too thin. Always too thin." `
  'Fussing.' "[warmly] Oh, Asa, dear! Come here, let me look at you. [tutting] Too thin. Always too thin."
L 3 $M $PEOPLE 'default lines' "My bread won't rise since the silence came. Dough needs a song, you know. Everything does." `
  'Wistful.' "[sighs] My bread won't rise since the silence came. Dough needs a song, you know. Everything does."
L 3 $M $PEOPLE 'default lines' "If you're going north past the meadow, there's something big kneeling in the clearing up there. Grey as old flour, and twice as stubborn." `
  'Warning, homely simile.' "If you're going north past the meadow, there's something big kneeling in the clearing up there. Grey as old flour, and twice as stubborn."
L 3 $M $PEOPLE 'after stone' "The stone's singing! And would you believe it, my loaves came up golden this morning. Golden!" `
  'Overjoyed.' "[excited] The stone's singing! And would you believe it, my loaves came up golden this morning. Golden!"
L 3 $M $PEOPLE 'after stone' "Here, take a crust. No arguing. Heroes need crusts." `
  'Bossy love.' "Here, take a crust. No arguing. Heroes need crusts."
L 3 $M $PEOPLE 'after stone' "Now, that grey brute in the north clearing. Remember: when it sweeps, you swing. On the beat. Like kneading." `
  'Firm advice.' "Now, that grey brute in the north clearing. Remember: when it sweeps, you swing. On the beat. Like kneading."
L 3 $M $PEOPLE 'after warden' "The Warden's free! Oh, I could cry into my dough. I won't, mind. Salt's expensive." `
  'Happy tears, comic.' "[emotional] The Warden's free! Oh, I could cry into my dough. [laughs] I won't, mind. Salt's expensive."
L 3 $M $PEOPLE 'after warden' "Come by later, I'm baking a loaf shaped like your Helix. It's mostly a twisty roll, but don't tell anyone." `
  'Playful secret.' "Come by later, I'm baking a loaf shaped like your Helix. [whispers] It's mostly a twisty roll, but don't tell anyone."
L 3 $M $null 'salt errand, runtime count 1' "Three pots of sea-salt, dear - you've 1. They're stacked on the crates by the east dock." `
  'Gentle reminder.' "Three pots of sea-salt, dear - you've 1. They're stacked on the crates by the east dock."
L 3 $M $null 'salt errand, runtime count 2' "Three pots of sea-salt, dear - you've 2. They're stacked on the crates by the east dock." `
  'Gentle reminder.' "Three pots of sea-salt, dear - you've 2. They're stacked on the crates by the east dock."
# ---------------------------------------------------------------- The Rimewing (snow-leopard griffin, guardian of the Frostcrown peak)
L 1 'The Rimewing' $RIME 'talk 1/3' "Hold, little singer. You stand on the Rimewing's snow." `
  'First meeting: a big cat stopping a stranger. Proud and commanding, but not hostile; a low purr of curiosity.' `
  "[slowly] [deep voice] Hold, little singer. [pause] You stand on the Rimewing's snow."
L 1 'The Rimewing' $RIME 'talk 1/3' "I have kept this peak since the ice was young." `
  'Ancient pride, unhurried; let "since the ice was young" feel vast.' `
  "[proudly] I have kept this peak... since the ice was young."
L 1 'The Rimewing' $RIME 'talk 1/3' "Your song reached me on the wind. Small... but warm." `
  'Grudging warmth; a slight smile on "but warm".' `
  "Your song reached me on the wind. [pause] Small... [warmly] but warm."
L 1 'The Rimewing' $RIME 'talk 1/3' "Tread softly near the frozen shrine. I guard what sleeps there." `
  'A quiet warning from a protector; lower, serious.' `
  "[serious] Tread softly near the frozen shrine. [softly] I guard what sleeps there."
L 1 'The Rimewing' $RIME 'talk 2/3' "You came back. Most who see my wings do not." `
  'Mild surprise, a hint of amusement and respect.' `
  "[amused] You came back. [chuckles] Most who see my wings do not."
L 1 'The Rimewing' $RIME 'talk 2/3' "The silence crept even here. The wind forgot its song." `
  'Old sorrow; slow and heavy.' `
  "[sadly] The silence crept even here. [slowly] The wind forgot its song."
L 1 'The Rimewing' $RIME 'talk 2/3' "But when you play, the snow remembers." `
  'Wonder and gratitude, softening.' `
  "[warmly] But when you play... the snow remembers."
L 1 'The Rimewing' $RIME 'talk 2/3' "Wake the shrine's ice with your music. I will watch." `
  'A guardian giving his blessing; firm, majestic.' `
  "[determined] Wake the shrine's ice with your music. [proudly] I will watch."
L 1 'The Rimewing' $RIME 'talk 3/3' "Listen. The peak hums again, low and deep." `
  'Hushed awe; he is listening to the mountain.' `
  "[softly] Listen. [pause] The peak hums again... low and deep."
L 1 'The Rimewing' $RIME 'talk 3/3' "That is your doing, singer. I do not forget a gift." `
  'Solemn thanks, proud and warm.' `
  "[warmly] That is your doing, singer. [seriously] I do not forget a gift."
L 1 'The Rimewing' $RIME 'talk 3/3' "When the world grows quiet, look to the sky. I will be there." `
  'A promise; majestic, swelling gently at the end.' `
  "[slowly] When the world grows quiet, look to the sky. [proudly] I will be there."
L 3 'The Rimewing' $RIME 'repeat' "The wind is kind today, singer." `
  'Relaxed, content big cat.' "[contentedly] The wind is kind today, singer."
L 3 'The Rimewing' $RIME 'repeat' "Go on. I will keep the peak." `
  'Gruffly affectionate send-off.' "[warmly] Go on. I will keep the peak."
L 3 'The Rimewing' $RIME 'repeat' "Your song still warms the snow." `
  'Quiet fondness.' "[softly] Your song still warms the snow."
L 3 'The Rimewing' $RIME 'repeat' "Sing as you climb. The mountain likes it." `
  'Dry, wry humour.' "Sing as you climb. [chuckles] The mountain likes it."
# ---------------------------------------------------------------- Neve (arctic axolotl lake spirit)
L 1 'Neve' $NEVE 'talk 1/2' "Oh! You found my little window in the ice." `
  'Shy surprise turning to delight; a small gasp.' `
  "[gasps] Oh! [happy] You found my little window in the ice."
L 1 'Neve' $NEVE 'talk 1/2' "I am Neve. I have dreamed beneath this lake for a thousand winters." `
  'Soft, dreamy, ancient but childlike.' `
  "[shyly] I am Neve. [softly] I have dreamed beneath this lake... for a thousand winters."
L 1 'Neve' $NEVE 'talk 1/2' "Your footsteps were warm. I followed them." `
  'Innocent wonder, a little bashful.' `
  "[curious] Your footsteps were warm. [giggles] I followed them."
L 1 'Neve' $NEVE 'talk 1/2' "Would you sing for me, here by the water?" `
  'A hopeful, shy request.' `
  "[hopeful] [softly] Would you sing for me, here by the water?"
L 1 'Neve' $NEVE 'talk 2/2' "You came back! The ice feels lighter today." `
  'Bright, happy, airy.' `
  "[excited] You came back! [happy] The ice feels lighter today."
L 1 'Neve' $NEVE 'talk 2/2' "The silence froze my songs. Yours are melting them." `
  'A touch of sadness lifting into gratitude.' `
  "[sadly] The silence froze my songs. [warmly] Yours are melting them."
L 1 'Neve' $NEVE 'talk 2/2' "Visit when you like. I will always swim up to say hello." `
  'Sweet, sincere promise.' `
  "[sweetly] Visit when you like. I will always swim up to say hello."
L 3 'Neve' $NEVE 'repeat' "Hello again, little singer." `
  'Gentle, happy greeting.' "[softly] [happy] Hello again, little singer."
L 3 'Neve' $NEVE 'repeat' "Shh... the fish are dreaming." `
  'A playful whisper.' "[whispers] Shh... the fish are dreaming."
L 3 'Neve' $NEVE 'repeat' "The water is cold, but my heart is not." `
  'Tender, warm.' "[warmly] The water is cold... but my heart is not."
L 1 'Neve' $NEVE 'gift' "For you. It was sleeping at the bottom of the lake." `
  'Shy giving of a precious gift.' `
  "[shyly] For you. [softly] It was sleeping at the bottom of the lake."
L 1 'Neve' $NEVE 'gift' "Keep it warm." `
  'A tender little whisper.' "[whispers] Keep it warm."
# ---------------------------------------------------------------- Starlight Purr adoption (narration under the "Starlight Purr" tag)
L 1 'Starlight Purr' $PURR 'adoption 1/2' "A kitten made of starlight, fallen from the night sky. She has chosen you!" `
  'Narrator, fairy-tale wonder rising to delight on "She has chosen you!".' `
  "[softly] A kitten made of starlight, fallen from the night sky. [excited] She has chosen you!"
L 1 'Starlight Purr' $PURR 'adoption 2/2' 'Asa calls her "Purr". She''ll follow him everywhere, and her stars light the way after dark.' `
  'Narrator, warm and smiling; gentle close.' `
  '[warmly] Asa calls her "Purr". She''ll follow him everywhere, and her stars light the way after dark.'
)
