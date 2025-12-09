using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace MigrateData3to4
{
	static partial class Utils
	{
		internal static void LogMessage(string message)
		{
			System.Diagnostics.Trace.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ") + message);
		}

		internal static char GetLogFileSeparator(string line, char defSep)
		{
			// we know the dayfile and monthly log files start with
			// dd/MM/yy,NN,...
			// dd/MM/yy,hh:mm,N.N,....
			// so we just need to find the first separator after the date before a number

			var reg = LogFileSeparatorRegex().Match(line);
			if (reg.Success)
				return reg.Groups[1].Value[0];
			else
				return defSep;
		}

		internal static char GetDayFileTimeSeparator(string highGustTime, char defSep)
		{
			// we know the dayfile starts with
			// dd/MM/yy,NN,NN,hh:mm,...
			// so we just need to find the first separator after the first three fields and before a number
			var reg = DayFileTimeSeparatorRegex().Match(highGustTime);
			if (reg.Success)
				return reg.Groups[1].Value[0];
			else
				return defSep;
		}

		internal static char GetLogFileTimeSeparator(string line, char defSep)
		{
			// we know the monthly log files start with
			// dd/MM/yy,hh:mm,N.N,....
			// so we just need to find the first separator after the date and hour and before a number
			var reg = LogFileTimeSeparatorRegex().Match(line);
			if (reg.Success)
				return reg.Groups[1].Value[0];
			else
				return defSep;
		}

		internal static bool TryDetectNewLine(string path, out string newLine)
		{
			using var fs = File.OpenRead(path);
			char prevChar = '\0';

			// read the first 1000 characters to try and find a newLine
			for (var i = 0; i < 1000; i++)
			{
				int b;
				if ((b = fs.ReadByte()) == -1)
					break;

				char curChar = (char)b;

				if (curChar == '\n')
				{
					newLine = prevChar == '\r' ? "\r\n" : "\n";
					return true;
				}

				prevChar = curChar;
			}

			// Returning false means could not determine linefeed convention
			newLine = Environment.NewLine;
			return false;
		}

		internal static string DdmmyyStrToStr(string d)
		{
			// Horrible hack, but we have localised separators, but UK sequence, so localised parsing may fail
			// Determine separators from the strings, allow for multi-byte!
			var datSep = DateOrTimeSeparatorRegex().Match(d).Value;

			// Converts a date string in UK order to a string
			string[] date = d.Split(new string[] { datSep }, StringSplitOptions.None);

			return date[0] + "/" + date[1] + "/" + date[2];
		}

		internal static DateTime DdmmyyStrToDate(string d)
		{
			// Horrible hack, but we have localised separators, but UK sequence, so localised parsing may fail
			// Determine separators from the strings, allow for multi-byte!
			var datSep = DateOrTimeSeparatorRegex().Match(d).Value;

			// Converts a date string in UK order to a DateTime
			string[] date = d.Split(new string[] { datSep }, StringSplitOptions.None);

			int D = Convert.ToInt32(date[0]);
			int M = Convert.ToInt32(date[1]);
			int Y = Convert.ToInt32(date[2]);
			if (Y > 70)
			{
				Y += 1900;
			}
			else
			{
				Y += 2000;
			}

			return new DateTime(Y, M, D);
		}

		internal static DateTime DdmmyyhhmmStrToLocalDate(string d, ref List<DateTime> dates)
		{
			if (DateTime.TryParseExact(d, "dd/MM/yy HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
			{
				// if ambiguous attempt to map to correct DST offset
				if (TimeZoneInfo.Local.IsAmbiguousTime(result))
				{
					// This localDt maps to two possible UTC instants (fall-back overlap).
					// You can choose:
					//  - the earlier offset (daylight) or
					//  - the later offset (standard)
					var offsets = TimeZoneInfo.Local.GetAmbiguousTimeOffsets(result);
					TimeSpan chosenOffset;
					if (dates.Count > 0 && dates[^1] >= result)
					{
						chosenOffset = offsets[0];
					}
					else
					{
						chosenOffset = offsets[1];
						dates.Add(result);
					}

					var dto = new DateTimeOffset(result, chosenOffset);
					return dto.LocalDateTime;
				}
				else
				{
					// A “normal” unambiguous time
					dates.Clear();
					var offset = TimeZoneInfo.Local.GetUtcOffset(result);
					var dto = new DateTimeOffset(result, offset);
					return dto.LocalDateTime;
				}
			}
			return DateTime.MinValue;
		}

		internal static long ToUnixTime(DateTime dateTime)
		{
			var dateTimeOffset = new DateTimeOffset(dateTime);
			return dateTimeOffset.ToUnixTimeSeconds();
		}

		internal static string GetLogFileName(DateTime thedate)
		{
			var datestring = thedate.ToString("yyyy-MM");

			return datestring + "-log.txt";
		}

		internal static string GetExtraLogFileName(DateTime thedate)
		{
			var datestring = thedate.ToString("yyyy-MM");

			return "Extra-" + datestring + "-log.txt";
		}

		internal static string GetAirLinkLogFileName(DateTime thedate)
		{
			var datestring = thedate.ToString("yyyy-MM");

			return "AirLink-" + datestring + "-log.txt";
		}

		internal static DateTime ResolveAmbiguousTime(DateTime ambiguousTime, bool useDstTime)
		{
			// Time is not ambiguous
			if (!TimeZoneInfo.Local.IsAmbiguousTime(ambiguousTime))
			{
				return ambiguousTime.ToUniversalTime();
			}
			// Time is ambiguous
			else
			{
				var offsets = TimeZoneInfo.Local.GetAmbiguousTimeOffsets(ambiguousTime);
				var offset = TimeZoneInfo.Local.BaseUtcOffset;

				if (useDstTime)
				{
					for (var i = 0; i < offsets.Length; i++)
					{
						if (!offsets[i].Equals(TimeZoneInfo.Local.BaseUtcOffset))
						{
							offset = offsets[i];
							break;
						}
					}
				}
				return DateTime.SpecifyKind(ambiguousTime - offset, DateTimeKind.Utc);
			}
		}

		[GeneratedRegex(@"^\d{2}[^\d]+\d{2}[^\d]+\d{2}([^\d])")]
		private static partial Regex LogFileSeparatorRegex();

		[GeneratedRegex(@"^\d{2}([^\d])")]
		private static partial Regex DayFileTimeSeparatorRegex();

		[GeneratedRegex(@"^\d{2}[^\d]+\d{2}[^\d]+\d{2}[^\d]{1}\d{2}([^\d])")]
		private static partial Regex LogFileTimeSeparatorRegex();

		[GeneratedRegex(@"[^\d]+")]
		private static partial Regex DateOrTimeSeparatorRegex();
	}
}
