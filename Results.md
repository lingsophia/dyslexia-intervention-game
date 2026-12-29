## Common

| Field      | Description                                                                |
| ---------- | -------------------------------------------------------------------------- |
| type       | Game name                                                                  |
| levelNum   | What level user is on                                                      |
| maxScore   | Maximum possible score for the level                                       |
| completed  | Whether the user completed the level without failing or ending prematurely |
| totalScore | The total score user gets                                                  |
| totalTime  | The total time user used to answer question                                |

## Stage 1

### Visual_Dot

| Field          | Description                                                                                    |
| -------------- | ---------------------------------------------------------------------------------------------- |
| score          | If user input correctly                                                                        |
| userChoice     | User answer                                                                                    |
| correctChoice  | Correct ans                                                                                    |
| time           | Time from renderStart until user input                                                         |
| renderStart    | Time between question start and the first dot going to the answer direction                    |
| renderComplete | When the dots pointing to the answer direction meet a certain percentage based on question num |

### Visual_Click

| Field         | Description                                     |
| ------------- | ----------------------------------------------- |
| score         | Negative -> count mistakes user makes           |
| userChoice    | User answer                                     |
| correctChoice | Correct ans                                     |
| pos           | Where does the user click on the apple gird     |
| time          | Duration for the user to click since last apple |

### WM (WM_Visual)

| Field         | Description                                                               |
| ------------- | ------------------------------------------------------------------------- |
| score         | If user input correctly                                                   |
| userChoice    | The mole position user picked                                             |
| correctChoice | The correct mole position                                                 |
| time          | Duration for the user to click since last mole                            |
| pos           | The position of the current mole in correct sequence                      |
| seqNum        | Number of moles in sequence.How many times does user complete this number |
| replayCount   | How many times does user reply the sequence                               |
| distract      | The number of distraction in the sequence                                 |

## Stage 2

### Pitch_Dis & Rhythm_Dis

| Field         | Description                                        |
| ------------- | -------------------------------------------------- |
| score         | If user input correctly                            |
| userChoice    | User answer                                        |
| correctChoice | Correct ans                                        |
| time          | Time from audio complete playing until user input  |
| diff          | Data from level data, description of the two clips |
| clip1         | First audio that is played                         |
| clip2         | Second audio that is played                        |

### Pitch_Match

| Field         | Description                                                                                        |
| ------------- | -------------------------------------------------------------------------------------------------- |
| score         | 1: User input correctly <br/> 0: User is just listening to audio <br/> -1: User answer incorrectly |
| userChoice    | User answer                                                                                        |
| correctChoice | Correct ans                                                                                        |
| time          | Time from question audio complete playing until user input                                         |
| diff          | The distance from user picked tone to correct tone                                                 |
| qNum          | The question the user is currently on                                                              |

### Rhythm_Rep

This is a lot more accurate than matching the mochi to audio as Unity & devices might cause delay

| Field         | Description                                                                     |
| ------------- | ------------------------------------------------------------------------------- |
| score         | If user did click on mochi                                                      |
| userChoice    | When did user clicked since mochi starts moving                                 |
| correctChoice | When did the mochi actually pass through the black line and the audio is played |
| time          | The duration between sound played and user click                                |
| order         | The order of the beat played                                                    |
| isPractice    | Check if when user click is actually scoring or the three demo play             |
| qNum          | The question the user is currently on                                           |

### WMA (WM_Auditory)

| Field         | Description                                                                |
| ------------- | -------------------------------------------------------------------------- |
| score         | If user input correctly                                                    |
| userChoice    | The item user picked                                                       |
| correctChoice | The correct item                                                           |
| time          | Duration for the user to click since last item                             |
| pos           | The position of the current item in correct sequence                       |
| seqNum        | Number of plates in sequence.How many times does user complete this number |
| replayCount   | How many times does user reply the sequence                                |

## Stage 3

### PA_Onset

| Field         | Description                                                      |
| ------------- | ---------------------------------------------------------------- |
| score         | 1: User answered correctly <br/> 0: User answered incorrectly    |
| userChoice    | Selected onset audio option (`row[3]` or `row[5]`)               |
| correctChoice | Correct onset audio prompt (`row[1]`)                            |
| time          | Response reaction time from question completion until user click |
| question      | Full question row joined with pipe delimiter (`row[0]...row[5]`) |

### OR_Radical

### PA_Rhyme

| Field         | Description                                                        |
| ------------- | ------------------------------------------------------------------ |
| score         | 1: User answered correctly <br/> 0: User answered incorrectly      |
| userChoice    | Selected rhyme audio option (`row[5]` or `row[10]`)                |
| correctChoice | Correct rhyme audio choice (`row[11]`)                             |
| time          | Response reaction time from audio sequence completion until click  |
| question      | Full question row joined with pipe delimiter (`row[0]...row[11]`)  |

### OR_Sub

### PA_Tone

#### Mechanism 0: 聽音認圖 (MC, Levels 1–3)

| Field         | Description                                                       |
| ------------- | ----------------------------------------------------------------- |
| score         | 1: User answered correctly <br/> 0: User answered incorrectly     |
| userChoice    | Selected card option (`row[1]` or `row[2]`)                       |
| correctChoice | Correct card option (`row[3]`)                                    |
| time          | Response reaction time from audio play until user selection       |
| question      | Full question row joined with pipe delimiter (`row[0]...row[3]`)  |

#### Mechanism 1: 辨別聲調 (AXB, Levels 4–6)

| Field         | Description                                                       |
| ------------- | ----------------------------------------------------------------- |
| score         | 1: User answered correctly <br/> 0: User answered incorrectly     |
| userChoice    | Selected sound option (`row[0]` for A, `row[2]` for B)            |
| correctChoice | Correct sound option (`row[3]`)                                   |
| time          | Response reaction time from AXB audio sequence until selection    |
| question      | Full question row joined with pipe delimiter (`row[0]...row[3]`)  |

## Stage 4

### MA_Char

| Field         | Description                                                       |
| ------------- | ----------------------------------------------------------------- |
| score         | 1: User answered correctly <br/> 0: User answered incorrectly     |
| userChoice    | Selected word option (`cur[2 + selectedIdx]`)                     |
| correctChoice | Correct word option (`cur[5]`)                                    |
| time          | Response reaction time from question presentation until selection |
| question      | Full question row joined with pipe delimiter                      |
| choiceTrial   | Sequence of options selected across attempts                      |

### OPC_1_Drop

### MA_SX

### OPC_2_Pick

### SX_Order

## Train

### RDN

### WR
