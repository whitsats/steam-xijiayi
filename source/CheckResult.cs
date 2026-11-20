using System.Collections.Generic;

internal class CheckResult
{
	public bool LoginOk;

	public string Error = "";

	public int Candidates;

	public int Claimable;

	public int Failed;

	public List<string> NewTitles;
}
