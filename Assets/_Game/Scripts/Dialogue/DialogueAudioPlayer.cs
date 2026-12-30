using UnityEngine;
using System;
using System.Collections.Generic;

public class DialogueAudioPlayer : MonoBehaviour
{
    [Serializable]
    public struct SpeakerLineSound
    {
        public Speaker speaker;
        public SoundId sound;
    }

    [Header("Sound Library rows (None = silence)")]
    [SerializeField] private SoundId signDropSound;
    [SerializeField] private SoundId signRiseSound;
    [SerializeField] private SoundId defaultNewLineSound;
    [SerializeField] private SoundId choiceMoveSound;
    [SerializeField] private SoundId choiceConfirmSound;

    [Header("Optional: Music Notes per speaker")]
    [SerializeField] private List<SpeakerLineSound> speakerSounds = new List<SpeakerLineSound>();

    private Dictionary<Speaker, SoundId> _speakerLookup;

    private void Awake()
    {
        _speakerLookup = new Dictionary<Speaker, SoundId>();
        
        foreach (var speakerLine in speakerSounds)
        {
            if(speakerLine.sound != SoundId.None)
                _speakerLookup[speakerLine.speaker] = speakerLine.sound;
        }
    }

    void OnEnable()
    {
        DialogueAudioEvents.OnBarkSignDrop += PlaySignDrop;
        DialogueAudioEvents.OnBarkSignRise += PlaySignRise;
        DialogueAudioEvents.OnNewLine += PlayNewLine;
        DialogueAudioEvents.OnChoiceMoved += PlayChoiceMove;
        DialogueAudioEvents.OnChoiceConfirmed += PlayChoiceConfirm;
    }

    void OnDisable()
    {
        DialogueAudioEvents.OnBarkSignDrop -= PlaySignDrop;
        DialogueAudioEvents.OnBarkSignRise -= PlaySignRise;
        DialogueAudioEvents.OnNewLine -= PlayNewLine;
        DialogueAudioEvents.OnChoiceMoved -= PlayChoiceMove;
        DialogueAudioEvents.OnChoiceConfirmed -= PlayChoiceConfirm;
    }

    private void PlaySignDrop() => Sfx.Play(signDropSound);
    private void PlaySignRise() => Sfx.Play(signRiseSound);
    private void PlayChoiceMove() => Sfx.Play(choiceMoveSound);
    private void PlayChoiceConfirm() => Sfx.Play(choiceConfirmSound);

    private void PlayNewLine(Speaker speaker)
    {
        if(_speakerLookup != null && _speakerLookup.TryGetValue(speaker, out SoundId sound)) {
            Sfx.Play(sound);
            return;
        }
        
        Sfx.Play(defaultNewLineSound);
    }
}
