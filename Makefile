# dcli — gate targets.
#
# Every gate prints its own exit code as `LABEL_EXIT:<n>` and exits with it, so a
# result can be quoted rather than inferred from output that may look clean.
# `gates` runs the whole set with -k, so one run reports every failure.

SHELL := /bin/bash

# Active changes are found by the shell at run time, never expanded by make into recipe text,
# so a folder name under openspec/changes/ can't inject commands. Names outside
# [A-Za-z0-9._-] (or starting with `-`) are reported and refused rather than passed on.
FOR_EACH_CHANGE := for d in openspec/changes/*/; do \
		[ -d "$$d" ] || continue; \
		c=$$(basename "$$d"); \
		[ "$$c" = archive ] && continue; \
		if [[ ! "$$c" =~ ^[A-Za-z0-9._][A-Za-z0-9._-]*$$ ]]; then \
			printf 'refusing change folder with unsafe name: %q\n' "$$c" >&2; bad=1; continue; \
		fi;

.PHONY: build test format validate changes gates deps

build:
	@dotnet build; code=$$?; echo "BUILD_EXIT:$$code"; exit $$code

test:
	@dotnet test; code=$$?; echo "TEST_EXIT:$$code"; exit $$code

format:
	@dotnet format --verify-no-changes; code=$$?; echo "FORMAT_EXIT:$$code"; exit $$code

# Validates every active change. With no active change there is nothing to validate,
# so it passes — but says so, rather than passing silently.
# An unsafe folder name fails validation.
validate:
	@fail=0; bad=0; found=0; \
	$(FOR_EACH_CHANGE) \
		found=1; openspec validate "$$c" --strict || fail=1; \
	done; \
	[ $$bad -eq 0 ] || fail=1; \
	[ $$found -eq 1 ] || [ $$bad -eq 1 ] || echo "no active change under openspec/changes/ — nothing to validate"; \
	echo "VALIDATE_EXIT:$$fail"; exit $$fail

# One active change per line.
changes:
	@bad=0; \
	$(FOR_EACH_CHANGE) \
		printf '%s\n' "$$c"; \
	done

gates:
	@$(MAKE) --no-print-directory -k build test format validate; code=$$?; \
	echo "GATES_EXIT:$$code"; exit $$code

# Every tool and login in docs/dependencies.md — keep the two in step. Not part of
# `gates`: it checks the machine, not the code, and auth checks may need the network.
deps:
	@fail=0; \
	dotnet --version >/dev/null 2>&1 || { echo "MISSING dotnet — brew install --cask dotnet-sdk"; fail=1; }; \
	dotnet --version 2>/dev/null | grep -qE '^10\.0\.[4-9][0-9]{2}' || { echo "WRONG VERSION dotnet — need 10.0.400+"; fail=1; }; \
	openspec --version >/dev/null 2>&1 || { echo "MISSING openspec — npm install -g @fission-ai/openspec"; fail=1; }; \
	openspec --version 2>/dev/null | grep -q '^2\.' || { echo "WRONG VERSION openspec — need 2.x"; fail=1; }; \
	gh --version >/dev/null 2>&1 || { echo "MISSING gh — brew install gh"; fail=1; }; \
	gh auth status >/dev/null 2>&1 || { echo "NOT AUTHENTICATED gh — gh auth login"; fail=1; }; \
	echo "DEPS_EXIT:$$fail"; exit $$fail
