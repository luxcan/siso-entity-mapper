SISO Entity Mapper
==================

Maps each simulation system's own entity types to SISO entity types (SISO-REF-010).
Free to download; not for commercial use.

Requirements
------------
64-bit Windows 10 or 11. Nothing else to install: .NET is included in SisoEntityMapper.exe.

Getting started
---------------
1. Unzip the whole folder somewhere you can write to, for example Documents\SISO Entity Mapper.
   Keep the files together: the program reads Data\SISO-REF-010.xml when it creates a workbook.
2. Run SisoEntityMapper.exe.
   The program is not code-signed, so Windows SmartScreen may say "Windows protected your PC".
   Choose "More info", then "Run anyway". The first start takes a few seconds longer while it unpacks.
3. Choose New Workbook, pick where to save it, and choose whether to protect it with a password.

Your data
---------
- Each workbook is one file (.db) where you saved it. Copy that file to back it up or share it.
- A password, if you set one, is never stored. A lost password cannot be recovered.
- The program remembers the last workbook you opened, whether the Details pane was open, and
  the export columns when you tick "Remember These Columns", in
  %LOCALAPPDATA%\SisoEntityMapper\settings.json.

Removing it
-----------
Delete this folder and %LOCALAPPDATA%\SisoEntityMapper. Your workbook files are not touched.

Licences
--------
SISO-REF-010 is reprinted with permission from SISO Inc.
THIRD-PARTY-NOTICES.md and the Licenses folder hold the licences of the included software.
