using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class CommentEntry
{
    public string id;
    public string templateId;
    public CommentArchetype archetype;
    public string username;
    public string text;
    public float likeRatio;
    public bool isReply;
    public string parentId;
    [SerializeReference] public List<CommentEntry> replies =
        new List<CommentEntry>();
    public string referencedFeature;
    public bool isCallback;
}

[Serializable]
public sealed class CommentThread
{
    public string id;
    public string type;
    public CommentEntry root;
}
