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



    def test_dialogue_stage_directions_do_not_hide_or_flag_narration(self):
        with tempfile.TemporaryDirectory() as tmp:
            scene = Path(tmp) / 'SCENE_SCRIPT_M01.md'
            base = [sys.executable, str(SCRIPT), str(scene), '--min-han', '0']

            def run(line):
                scene.write_text('# 场景\n\n' + line + '\n\n## 实现注记\n无新增事实。\n', encoding='utf-8')
                return subprocess.run(
                    base, capture_output=True, encoding='utf-8', check=False,
                )

            for line in (
                '沈砾：我不能把船交给他。',
                '沈砾（低头：看着缆绳又回头望向码头边正在等船的伙伴们）：我不能把船交给他。',
                '沈砾(低头:看着缆绳) : 我不能把船交给他。',
            ):
                with self.subTest(dialogue=line):
                    result = run(line)
                    self.assertEqual(result.returncode, 0, result.stdout)

            for line in (
                '沈砾（低头：不自动播放画面）',
                '〔分岔〕不自动播放画面：走向码头。',
                '他停下，转身：不自动播放画面。',
                '[操作：不自动播放画面]',
            ):
                with self.subTest(narration=line):
                    result = run(line)
                    self.assertEqual(result.returncode, 1, result.stdout)
                    self.assertIn('设计元话', result.stdout)



    def test_scene_requires_implementation_notes_even_without_fact_registry(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            scene = root / 'SCENE_SCRIPT_M01.md'
            facts = root / 'facts.md'
            facts.write_text('| departed_harbor | 离港 |\n', encoding='utf-8')
            base = [sys.executable, str(SCRIPT), str(scene), '--min-han', '0']
            body = '# 场景\n\n船离开港口。\n'

            def run(*args):
                return subprocess.run(
                    [*base, *map(str, args)], capture_output=True,
                    encoding='utf-8', check=False,
                )

            for args in ((), ('--facts', facts)):
                with self.subTest(args=args):
                    for suffix in ('', '\n### 实现注记\n无新增事实。\n',
                                   '\n##实现注记\n不自动播放画面。\n',
                                   '\n##\n实现注记\n不自动播放画面。\n',
                                   '\n##\n\n实现注记\n不自动播放画面。\n'):
                        scene.write_text(body + suffix, encoding='utf-8')
                        result = run(*args)
                        self.assertEqual(result.returncode, 1, result.stdout)
                        self.assertIn('缺少实现注记', result.stdout)
                    for heading in ('## 实现注记', '##\t实现注记',
                                    '   ## 实现注记（接线）'):
                        scene.write_text(body + '\n' + heading + '\n无新增事实。\n',
                                         encoding='utf-8')
                        self.assertEqual(run(*args).returncode, 0)



    def test_complete_inventory_rejects_missing_duplicate_and_unknown_scenes(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            chapters = (
                ['P0'] + ['M%02d' % i for i in range(17)]
                + ['RC%02d' % i for i in range(1, 6)]
                + ['ST%02d' % i for i in range(1, 7)]
            )
            body = '# 场景\n\n船离开港口。\n\n## 实现注记\n无新增事实。\n'
            base = [sys.executable, str(SCRIPT), str(root),
                    '--min-han', '0', '--min-han-side', '0']

            def run(*args):
                return subprocess.run(
                    [*base, *args], capture_output=True, encoding='utf-8',
                    check=False,
                )

            for chapter in chapters:
                (root / ('SCENE_SCRIPT_%s.md' % chapter)).write_text(
                    body, encoding='utf-8')
            self.assertEqual(run('--require-complete').returncode, 0)

            missing = root / 'SCENE_SCRIPT_M16.md'
            missing.unlink()
            self.assertEqual(run().returncode, 0, 'Partial lint remains supported')
            result = run('--require-complete')
            self.assertEqual(result.returncode, 2, result.stdout)
            self.assertIn('缺少场景', result.stderr)
            self.assertIn(missing.name, result.stderr)
            missing.write_text(body, encoding='utf-8')

            nested = root / 'duplicate'
            nested.mkdir()
            duplicate = nested / 'SCENE_SCRIPT_M00.md'
            duplicate.write_text(body, encoding='utf-8')
            result = run('--require-complete')
            self.assertEqual(result.returncode, 2, result.stdout)
            self.assertIn('重复场景', result.stderr)
            self.assertIn(duplicate.name, result.stderr)
            duplicate.unlink()

            unknown = root / 'SCENE_SCRIPT_M99.md'
            unknown.write_text(body, encoding='utf-8')
            result = run('--require-complete')
            self.assertEqual(result.returncode, 2, result.stdout)
            self.assertIn('未知场景', result.stderr)
            self.assertIn(unknown.name, result.stderr)
            unknown.unlink()
            self.assertEqual(run('--require-complete').returncode, 0)

            single = subprocess.run(
                [sys.executable, str(SCRIPT), str(missing), '--require-complete',
                 '--min-han', '0'], capture_output=True, encoding='utf-8',
                check=False,
            )
            self.assertEqual(single.returncode, 2, single.stdout)
            self.assertIn('--require-complete', single.stderr)


if __name__ == '__main__':
    unittest.main()
