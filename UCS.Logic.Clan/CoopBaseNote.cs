using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;

namespace UCS.Logic.Clan;

public class CoopBaseNote
{
	public string NoteTxt;

	public string NoteEditorAvatarName;

	public int NoteState;

	public CoopBaseNote()
	{
		NoteTxt = "";
		NoteEditorAvatarName = "";
		NoteState = 0;
	}

	public CoopBaseNote(string noteTxt, string noteEditorAvatarName, int noteState)
	{
		NoteTxt = noteTxt ?? "";
		NoteEditorAvatarName = noteEditorAvatarName ?? "";
		NoteState = noteState;
	}

	public byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			list.AddString(NoteTxt ?? "");
			list.AddString(NoteEditorAvatarName ?? "");
			list.AddInt(NoteState);
			return list.ToArray();
		}
	}

	public JObject SaveToJObject => new JObject
	{
		{ "NoteTxt", NoteTxt },
		{ "NoteEditorAvatarName", NoteEditorAvatarName },
		{ "NoteState", NoteState }
	};

	public void LoadFromJObject(JObject jobj)
	{
		NoteTxt = jobj.Value<string>("NoteTxt") ?? "";
		NoteEditorAvatarName = jobj.Value<string>("NoteEditorAvatarName") ?? "";
		NoteState = jobj.Value<int?>("NoteState") ?? 0;
	}
}
