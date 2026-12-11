"""Run with: python -m unittest discover tools/llmbot"""
import tempfile
import unittest
from pathlib import Path

import bot
import wizard

SCORE = """=== Botolf ===
HP: [##########----------] 55/110 (50%)
Level: 1
Experience: 90
XP to next level: 10
In combat with: goblin
Session time: 2s
Total playtime: 2s"""

MEADOW = """=== A Quiet Meadow ===
Soft grass sways.
Exits: south, west, north"""


class ServerText(unittest.TestCase):
    def test_telnet_negotiation_is_removed(self):
        self.assertEqual((b"ab", b""), bot.strip_telnet(b"a\xff\xfb\x01\xff\xfa\x1fxx\xff\xf0b"))

    def test_a_split_sequence_is_kept_for_the_next_read(self):
        self.assertEqual((b"a", b"\xff\xfb"), bot.strip_telnet(b"a\xff\xfb"))

    def test_score_is_read_and_taken_out_of_the_text(self):
        status, rest = bot.parse_score("a goblin snarls!\n" + SCORE + "\ngoblin attacks you!")
        self.assertEqual((55, 110, "goblin"), (status["hp"], status["max_hp"], status["fighting"]))
        self.assertNotIn("Experience", rest)
        self.assertIn("goblin attacks you!", rest)

    def test_a_room_before_the_score_sheet_stays(self):
        status, rest = bot.parse_score(MEADOW + "\n" + SCORE)
        self.assertEqual(55, status["hp"])
        self.assertIn("A Quiet Meadow", rest)


class Commands(unittest.TestCase):
    def test_game_commands_pass(self):
        for command in ["north", "kill skrix", "cast mend", "quest take goblin"]:
            self.assertEqual(command, bot.check_command(command))

    def test_account_and_session_commands_are_refused(self):
        for command in ["password", "sshkey add ssh-rsa AAAA", "quit", "colors on", "patch me hp 1", ""]:
            self.assertIsNone(bot.check_command(command), command)

    def test_only_the_first_line_is_sent(self):
        self.assertEqual("look", bot.check_command("look\npassword"))

    def test_reply_in_a_code_fence_is_read(self):
        self.assertEqual("n", bot.parse_reply('```json\n{"command": "n"}\n```')["command"])


class MapMemory(unittest.TestCase):
    def test_walking_draws_the_map(self):
        with tempfile.TemporaryDirectory() as folder:
            memory = bot.Memory(Path(folder) / "m.json")
            memory.see("=== A Worn Path ===\nDust.\nExits: north, south")
            memory.see(MEADOW, "n")
            memory.save()
            again = bot.Memory(Path(folder) / "m.json")
            self.assertEqual("A Quiet Meadow", again.rooms["A Worn Path"]["north"])
            self.assertEqual("?", again.rooms["A Quiet Meadow"]["west"])


class FakeGame:
    """Answers ledit as the server does."""

    def __init__(self, files):
        self.files = files

    def ask(self, line, **_):
        parts = line.split(" ", 3)
        path = parts[1]
        if len(parts) == 2:
            return f"=== /{path} ({len(self.files[path])} lines) ===" if path in self.files else "File not found"
        lines = self.files.setdefault(path, [])
        if parts[2] == "append":
            lines.append(parts[3])
            return "Appended line"
        if parts[2].startswith("-"):
            del lines[int(parts[2][1:]) - 1]
            return "Deleted line"
        lines[int(parts[2]) - 1] = parts[3]
        return "Replaced line"


class Wizard(unittest.TestCase):
    def test_building_commands_pass(self):
        for command in ["dig down beach outdoor", "create item shell", "write Rooms/beach.cs",
                        "link east Rooms/beach.cs", "cat Rooms/meadow.cs", "reload Items/shell.cs", "done"]:
            self.assertEqual(command, wizard.check_command(command))

    def test_admin_commands_and_other_paths_are_refused(self):
        for command in ["shutdown", "zap alice --force", "ban mats", "patch me hp 1", "force tom say hi",
                        "write std/room.cs", "write Rooms/Homes/m/mats/home.cs", "write Rooms/../x.cs",
                        "dig north ../std/x", "create item /std/x", "password"]:
            self.assertIsNone(wizard.check_command(command), command)

    def test_a_new_file_is_typed_in_and_can_be_rewritten_shorter(self):
        game, built = FakeGame({}), set()
        wizard.write_file(game, built, "Items/shell.cs", "one\n\n    two\nthree")
        self.assertEqual(["one", "two", "three"], game.files["Items/shell.cs"])
        wizard.write_file(game, built, "Items/shell.cs", "new")
        self.assertEqual(["new"], game.files["Items/shell.cs"])

    def test_a_file_that_was_already_there_is_left_alone(self):
        game = FakeGame({"Rooms/meadow.cs": ["old"]})
        reply = wizard.write_file(game, set(), "Rooms/meadow.cs", "new")
        self.assertIn("may not rewrite", reply)
        self.assertEqual(["old"], game.files["Rooms/meadow.cs"])


if __name__ == "__main__":
    unittest.main()
