using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

internal class ClaimStore
{
	private readonly object _lock = new object();

	private Dictionary<string, ClaimRecord> _items = new Dictionary<string, ClaimRecord>();

	private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

	public int Count
	{
		get
		{
			lock (_lock)
			{
				return _items.Count;
			}
		}
	}

	public void Load()
	{
		try
		{
			if (File.Exists(Config.ClaimedFile))
			{
				string input = File.ReadAllText(Config.ClaimedFile, Encoding.UTF8);
				Dictionary<string, ClaimRecord> dictionary = Json.Deserialize<Dictionary<string, ClaimRecord>>(input);
				if (dictionary != null)
				{
					_items = dictionary;
				}
			}
		}
		catch (Exception ex)
		{
			Config.LogError("读取领取记录失败: " + ex.Message);
		}
	}

	public void Save()
	{
		try
		{
			Dictionary<string, ClaimRecord> obj;
			lock (_lock)
			{
				obj = new Dictionary<string, ClaimRecord>(_items);
			}
			Directory.CreateDirectory(Config.DataDir);
			File.WriteAllText(Config.ClaimedFile, Json.Serialize(obj), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		}
		catch (Exception ex)
		{
			Config.LogError("保存领取记录失败: " + ex.Message);
		}
	}

	public bool Has(string appid)
	{
		lock (_lock)
		{
			return _items.ContainsKey(appid);
		}
	}

	public void Add(string appid, ClaimRecord rec)
	{
		lock (_lock)
		{
			_items[appid] = rec;
		}
		Save();
	}
}
