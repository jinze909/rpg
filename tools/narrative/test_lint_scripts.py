"""CLI regressions for the optional narrative fact registry."""
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

SCRIPT = Path(__file__).with_name('lint_scripts.py')


class FactRegistryCliTests(unittest.TestCase):
    def test_supplied_registry_is_required_to_be_readable_and_populated(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            scene = root / 'SCENE_SCRIPT_M01.md'
            scene.write_text(
                '# 场景\n\n船离开港口。\n\n## 实现注记\n`departed_harbor`\n',
                encoding='utf-8',
            )
            facts = root / 'facts.md'
            base = [sys.executable, str(SCRIPT), str(scene), '--min-han', '0']

            def run(*args):
                return subprocess.run(
                    [*base, *map(str, args)], capture_output=True,
                    encoding='utf-8', check=False,
                )

            self.assertEqual(run().returncode, 0, 'Omitting --facts is supported')
            for path in ('', facts, root):
                result = run('--facts', path)
                self.assertEqual(result.returncode, 2, result.stdout)
                self.assertIn('--facts', result.stderr)

            for content in ('', '# 事实表\n暂无登记\n', None):
                if content is None:
                    facts.write_bytes(b'\xff')
                else:
                    facts.write_text(content, encoding='utf-8')
                result = run('--facts', facts)
                self.assertEqual(result.returncode, 2, result.stdout)
                self.assertIn('--facts', result.stderr)

            facts.write_text('| returned_harbor | 回港 |\n', encoding='utf-8')
            result = run('--facts', facts)
            self.assertEqual(result.returncode, 1, result.stdout)
            self.assertIn('departed_harbor', result.stdout)

            facts.write_text('| departed_harbor | 离港 |\n', encoding='utf-8')
            self.assertEqual(run('--facts', facts).returncode, 0)


    def test_directory_must_contain_at_least_one_scene(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            facts = root / 'facts.md'
            facts.write_text('| departed_harbor | 离港 |\n', encoding='utf-8')
            base = [sys.executable, str(SCRIPT), str(root), '--min-han', '0']

            def run(*args):
                return subprocess.run(
                    [*base, *map(str, args)], capture_output=True,
                    encoding='utf-8', check=False,
                )

            for args in ((), ('--facts', facts)):
                with self.subTest(args=args):
                    result = run(*args)
                    self.assertEqual(result.returncode, 2, result.stdout)
                    self.assertIn('SCENE_SCRIPT_', result.stderr)

            nested = root / 'chapters'
            nested.mkdir()
            (nested / 'SCENE_SCRIPT_M01.md').write_text(
                '# 场景\n\n船离开港口。\n\n## 实现注记\n`departed_harbor`\n',
                encoding='utf-8',
            )
            self.assertEqual(run('--facts', facts).returncode, 0)


if __name__ == '__main__':
    unittest.main()
