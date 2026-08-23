/**
 * Builds and publishes the RAP OR DIE demo feedback form.
 *
 * Run buildRapOrDieDemoSurvey() once from script.google.com while signed in to
 * the Google account that owns the form. The script only removes an empty
 * starter question or questions whose titles exactly match this survey, so it
 * will stop instead of overwriting unrelated form content.
 */
function buildRapOrDieDemoSurvey() {
  const formId = '137xJJvC2gsfr7X-9HKPTySYompJpUENXq_8wHQBnB48';
  const form = FormApp.openById(formId);
  const surveyTitles = [
    'How much did you enjoy the demo?',
    'How easy was it to understand how to play the game?',
    "Was there anything you didn't understand or got stuck on?",
    'Would you want to keep playing if there were more content?',
    'What was the most fun part? (Select all that apply)',
    'What was the least fun or most frustrating part? (Select all that apply)',
    'After playing, did you understand what your long-term goal was?',
    'Which features would make you most excited to keep playing? (Select up to 3)',
    'How did you feel about the beats/music?',
    'Anything you want to tell the developer?'
  ];

  const existingItems = form.getItems();
  const unexpectedItems = existingItems.filter(function(item) {
    const title = item.getTitle().trim();
    return title !== '' && surveyTitles.indexOf(title) === -1;
  });
  if (unexpectedItems.length > 0) {
    throw new Error(
      'Stopped: this form contains unrelated questions. Nothing was changed.'
    );
  }

  // Recover safely from an empty starter question or an interrupted run of
  // this exact script, while refusing to remove unrelated user content.
  for (let index = existingItems.length - 1; index >= 0; index--) {
    form.deleteItem(existingItems[index]);
  }

  form.setTitle('RAP OR DIE Demo Feedback');
  form.setDescription(
    'Thanks for playing the RAP OR DIE demo. Your feedback will help shape the next version.'
  );
  form.setConfirmationMessage(
    'Thanks for the feedback — every answer helps make RAP OR DIE better.'
  );
  form.setProgressBar(false);
  form.setShowLinkToRespondAgain(false);

  form.addScaleItem()
    .setTitle(surveyTitles[0])
    .setBounds(1, 5)
    .setLabels('Not at all', 'Loved it')
    .setRequired(false);

  form.addScaleItem()
    .setTitle(surveyTitles[1])
    .setBounds(1, 5)
    .setLabels('Very confusing', 'Very easy to understand')
    .setRequired(false);

  form.addCheckboxItem()
    .setTitle(surveyTitles[2])
    .setChoiceValues([
      'How to make a beat',
      'How to choose sounds',
      'How to write/generate lyrics',
      'How to record vocals',
      'How to release a song',
      'How the AI rating works',
      'What fans / reputation mean',
      'What I was supposed to do next',
      'Nothing — everything was clear'
    ])
    .showOtherOption(true)
    .setRequired(false);

  form.addMultipleChoiceItem()
    .setTitle(surveyTitles[3])
    .setChoiceValues([
      'Definitely',
      'Probably',
      'Not sure',
      'Probably not',
      'Definitely not'
    ])
    .setRequired(false);

  form.addCheckboxItem()
    .setTitle(surveyTitles[4])
    .setChoiceValues([
      'Making beats',
      'Writing/generating lyrics',
      'Recording my own rap',
      'Seeing the rating & comments',
      'Growing the label / gaining fans',
      'Events & challenges',
      'Diss & freestyle'
    ])
    .showOtherOption(true)
    .setRequired(false);

  form.addCheckboxItem()
    .setTitle(surveyTitles[5])
    .setChoiceValues([
      'Making beats',
      'Lyrics',
      'Recording',
      'Rating & comments',
      'Diss & freestyle',
      'UI / controls',
      'Waiting/loading',
      "I wasn't sure what to do"
    ])
    .showOtherOption(true)
    .setRequired(false);

  form.addMultipleChoiceItem()
    .setTitle(surveyTitles[6])
    .setChoiceValues([
      'Yes, very clearly',
      'Kind of',
      'Not really',
      'No'
    ])
    .setRequired(false);

  const featureItem = form.addCheckboxItem()
    .setTitle(surveyTitles[7])
    .setChoiceValues([
      'New city areas',
      'More beat styles & sounds',
      'Diss battles',
      'Freestyle challenges',
      'Influencer / viral challenges',
      'Concerts',
      'Producer collaborations',
      'Featuring other rappers',
      'Recruiting artists to your label',
      'Weird/random events'
    ])
    .setRequired(false);
  featureItem.setValidation(
    FormApp.createCheckboxValidation()
      .setHelpText('Please select no more than 3 features.')
      .requireSelectAtMost(3)
      .build()
  );

  form.addMultipleChoiceItem()
    .setTitle(surveyTitles[8])
    .setChoiceValues([
      '🔥 I actually liked them',
      'Pretty good',
      'Okay',
      'They need improvement',
      "I really didn't like them"
    ])
    .setRequired(false);

  form.addParagraphTextItem()
    .setTitle(surveyTitles[9])
    .setRequired(false);

  form.setPublished(true);
  form.setAcceptingResponses(true);

  console.log('Published URL: ' + form.getPublishedUrl());
  console.log('Editor URL: ' + form.getEditUrl());
}
