<script setup lang="ts">
import { convertToKebabCase } from '@/helpers/convertToKebabCase'
import { computed } from 'vue'

const props = defineProps<{
  label: string
}>()

const value = defineModel<number>({ default: 0 })
const labelFormatted = computed(() => convertToKebabCase(props.label))
</script>

<template>
  <div class="pagtabok-label">
    <label :for="labelFormatted">{{ label }}</label>
    <input v-model.number="value" type="range" :id="labelFormatted" :min="0" :max="1" :value="value" step="0.0000001" />
  </div>
</template>

<style scoped>
.pagtabok-label {
  display: grid;
  grid-template-columns: repeat(2, max-content);
  align-items: center;
  gap: 1rem;
}
</style>
